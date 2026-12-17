using Rezervise.Domain.Availability;
using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public record CapacityReport(Guid BusinessId, string Metric, DateTime? From, DateTime? To, string GroupBy, int Days) : IRequest<Result<object>>;

public sealed class ReportHandler(CapacityScope scope, IUnitOfWork db, IDateTimeService clock, IFeatureAccessService features, IReportFacts? facts = null)
    : IRequestHandler<CapacityReport, Result<object>>
{
    public static decimal Ratio(decimal n, decimal d) => d == 0 ? 0 : Math.Round(n * 100 / d, 2);
    public async Task<Result<object>> Handle(CapacityReport q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, FeatureCodes.AdvancedReporting, ct);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var id = q.BusinessId;
        var today = clock.ToBusinessLocalTime(clock.UtcNow).Date;
        var last = q.To?.Date ?? today;
        var first = q.From?.Date ?? last.AddDays(-29);
        if (last < first || (last - first).TotalDays >= 93 || q.Days is < 1 or > 30 || q.GroupBy is not ("day" or "hour" or "employee" or "service"))
            return Result<object>.Failure(Error.Validation("Rapor aralığı en fazla 93 gün, öngörü 1–30 gün olmalıdır."));
        var from = clock.ToUtc(first);
        var to = clock.ToUtc(last.AddDays(1));
        if (q.Metric == "margins")
        {
            if (facts == null || !await features.IsEnabledAsync(id, FeatureCodes.CashManagement, ct) ||
                !await features.IsEnabledAsync(id, FeatureCodes.CommissionManagement, ct)) return Result<object>.Failure(FeatureErrors.NotEnabled());
            return Result<object>.Success(await facts.Margins(id, from, to, ct));
        }
        var rows = await db.Repository<Appointment>().FindAsync(x => x.BusinessId == id && !x.IsDeleted && x.AppointmentDate >= from && x.AppointmentDate < to, ct);
        var sales = await db.Repository<Sale>().FindAsync(x => x.BusinessId == id && !x.IsDeleted && x.AppointmentId != null && x.Status == EnumSaleStatus.Completed &&
            x.SoldAt >= from && x.SoldAt < to, ct);
        var saleIds = sales.Select(x => x.Id).ToArray();
        var adjustments = (await db.Repository<Payment>().FindAsync(x => x.BusinessId == id && !x.IsDeleted && x.IsRefund &&
            saleIds.Contains(x.SaleId), ct)).ToLookup(x => x.SaleId);
        var totals = sales.GroupBy(x => x.AppointmentId!.Value).ToDictionary(g => g.Key, g => g.Sum(s => s.GrandTotal - adjustments[s.Id].Sum(p => p.Amount)));
        decimal Revenue(Appointment a) => a.Status == EnumAppointmentStatus.Completed ? totals.GetValueOrDefault(a.Id, a.FinalPrice ?? 0) : 0;
        if (q.Metric == "channels")
        {
            if (!await features.IsEnabledAsync(id, FeatureCodes.MarketingAttribution, ct)) return Result<object>.Failure(FeatureErrors.NotEnabled());
            var attrs = await db.Repository<AppointmentAttribution>().FindAsync(x => x.BusinessId == id && x.AttributedAt >= from && x.AttributedAt < to && !x.IsDeleted, ct);
            var costs = await db.Repository<CampaignSpend>().FindAsync(x => x.BusinessId == id && x.SpendDate >= from && x.SpendDate < to && !x.IsDeleted, ct);
            var revenue = rows.ToDictionary(a => a.Id, Revenue);
            return Result<object>.Success(attrs.GroupBy(x => x.CampaignId).Select(g =>
            {
                var gross = g.Select(a => a.AppointmentId).Distinct().Sum(k => revenue.GetValueOrDefault(k));
                var spent = costs.Where(x => x.CampaignId == g.Key).Sum(x => x.Amount);
                return new { CampaignId = g.Key, Source = g.First().LastTouchSource, Revenue = gross, Spend = spent, Roi = spent > 0 ? Ratio(gross - spent, spent) : (decimal?)null };
            }));
        }
        var dates = Enumerable.Range(0, (last - first).Days + 1).Select(i => first.AddDays(i)).ToArray();
        var local = rows.ToDictionary(x => x.Id, x => clock.ToBusinessLocalTime(x.AppointmentDate));
        if (q.Metric == "forecast")
        {
            var daily = dates.Select(d => rows.Count(a => local[a.Id].Date == d && a.Status != EnumAppointmentStatus.Cancelled)).TakeLast(14).ToList();
            var mean = Math.Round(daily.Average(), 1);
            var error = daily.Skip(7).Select((actual, i) => Math.Abs(actual - daily.Skip(i).Take(7).Average())).DefaultIfEmpty().Average();
            return Result<object>.Success(Enumerable.Range(1, q.Days).Select(i => new
            {
                Date = last.AddDays(i),
                ExpectedAppointments = mean,
                BacktestMeanAbsoluteError = daily.Count > 7 ? (double?)Math.Round(error, 2) : null
            }));
        }
        var business = (await db.Repository<Business>().GetByIdWithIncludesAsync(id, ct, b => b.WorkingHours, b => b.SpecialClosures))!;
        var employees = await db.Repository<Employee>().FindWithIncludesAsync(x => x.BusinessId == id && x.IsActive && !x.IsDeleted && x.IsAvailableForBooking,
            ["WorkingHours", "TimeOffs", "EmployeeServices"], ct);
        var ids = employees.Select(e => e.Id).ToArray();
        var overrides = await db.Repository<EmployeeSpecialWorkingHour>().FindAsync(x => ids.Contains(x.EmployeeId) && x.Date >= first && x.Date <= last && !x.IsDeleted, ct);
        var serviceLimits = new Dictionary<Guid, int>();
        if (q.GroupBy == "service" && await features.IsEnabledAsync(id, FeatureCodes.ResourceCapacity, ct))
        {
            var resources = (await db.Repository<Resource>().FindAsync(x => x.BusinessId == id && !x.IsDeleted, ct)).ToDictionary(x => x.Id);
            var keys = resources.Keys.ToArray();
            var links = await db.Repository<ServiceResource>().FindAsync(x => keys.Contains(x.ResourceId) && !x.IsDeleted, ct);
            foreach (var groupLink in links.GroupBy(x => x.ServiceId))
                serviceLimits[groupLink.Key] = groupLink.Min(x => resources[x.ResourceId].IsActive ? resources[x.ResourceId].Capacity / Math.Max(1, x.Quantity) : 0);
        }
        var simultaneous = new Dictionary<(Guid, DateTime), int>();
        var capacity = new Dictionary<string, int>();
        var used = new Dictionary<string, int>();
        var group = q.Metric == "heatmap" ? "heatmap" : q.GroupBy;
        string Key(DateTime time, Guid employee, Guid service) => group switch
        {
            "employee" => employee.ToString(),
            "service" => service.ToString(),
            "hour" => time.ToString("HH"),
            "heatmap" => time.ToString("yyyy-MM-dd HH"),
            _ => time.ToString("yyyy-MM-dd")
        };
        foreach (var employee in employees)
            foreach (var date in dates)
            {
                var special = overrides.FirstOrDefault(x => x.EmployeeId == employee.Id && x.Date == date);
                var day = AvailabilityPolicy.ResolveEffectiveDay(business, employee, special, date);
                if (day == null) continue;
                var serviceIds = group == "service" ? employee.EmployeeServices.Where(x => x.IsActive && !x.IsDeleted).Select(x => x.ServiceId).Distinct().ToArray() : new[] { Guid.Empty };
                for (var t = date + day.StartTime; t.AddMinutes(5) <= date + day.EndTime; t = t.AddMinutes(5))
                {
                    var end = t.AddMinutes(5);
                    if (!day.Covers(t, end) || business.IsClosedBySpecialClosure(t, end) || employee.IsOnApprovedTimeOff(t, end)) continue;
                    foreach (var service in serviceIds)
                    {
                        if (serviceLimits.TryGetValue(service, out var max))
                        {
                            var count = simultaneous.GetValueOrDefault((service, t));
                            if (count >= max) continue;
                            simultaneous[(service, t)] = count + 1;
                        }
                        var key = Key(t, employee.Id, service);
                        capacity[key] = capacity.GetValueOrDefault(key) + 5;
                    }
                }
            }
        foreach (var a in rows.Where(a => a.Status is EnumAppointmentStatus.Completed or EnumAppointmentStatus.Pending or EnumAppointmentStatus.Confirmed)
            .DistinctBy(a => (a.EmployeeId, a.AppointmentDate, a.EndTime)))
        {
            var end = clock.ToBusinessLocalTime(a.EndTime ?? a.AppointmentDate);
            for (var t = local[a.Id]; t < end; t = t.AddMinutes(5))
            {
                var key = Key(t, a.EmployeeId, a.ServiceId);
                used[key] = used.GetValueOrDefault(key) + Math.Min(5, (int)(end - t).TotalMinutes);
            }
        }
        var groups = rows.ToLookup(a => Key(local[a.Id], a.EmployeeId, a.ServiceId));
        var recovered = await db.Repository<WaitlistOffer>().FindAsync(x => x.BusinessId == id && x.SlotStart >= from && x.SlotStart < to &&
            x.Status == EnumWaitlistOfferStatus.Accepted && !x.IsDeleted, ct);
        var items = capacity.Keys.Union(used.Keys).Union(groups.Select(g => g.Key)).Order().Select(key =>
        {
            var appointments = groups[key].ToList();
            var count = appointments.Count;
            var minutes = capacity.GetValueOrDefault(key);
            var booked = used.GetValueOrDefault(key);
            var gross = appointments.Sum(Revenue);
            var completed = appointments.Count(x => x.Status == EnumAppointmentStatus.Completed);
            return new
            {
                Key = key,
                Count = count,
                CapacityMinutes = minutes,
                UsedMinutes = booked,
                FreeMinutes = Math.Max(0, minutes - booked),
                Occupancy = Ratio(booked, minutes),
                NoShow = Ratio(appointments.Count(x => x.IsNoShow), count),
                Cancelled = Ratio(appointments.Count(x => x.Status == EnumAppointmentStatus.Cancelled), count),
                Confirmed = Ratio(appointments.Count(x => x.ConfirmedAt != null || x.Status is EnumAppointmentStatus.Confirmed or EnumAppointmentStatus.Completed), count),
                Revenue = gross,
                RevPash = minutes == 0 ? 0 : Math.Round(gross * 60 / minutes, 2),
                PerAppointment = completed == 0 ? 0 : Math.Round(gross / completed, 2)
            };
        }).ToArray();
        return Result<object>.Success(new
        {
            Items = items,
            WaitlistRecovered = recovered.Count,
            RecoveredRevenue = rows.Where(a => recovered.Any(x => x.AcceptedAppointmentId == a.Id)).Sum(Revenue),
            Customers = facts == null ? null : await facts.Customers(id, from, to, ct),
            Discounts = rows.Where(a => a.Status == EnumAppointmentStatus.Completed && a.PriceRuleId.HasValue)
                .GroupBy(a => a.PriceRuleId).Select(g => new { RuleId = g.Key, Visits = g.Count(), Savings = g.Sum(a => a.DiscountAmount), Revenue = g.Sum(Revenue) }),
            Total = rows.Count,
            Occupancy = Ratio(used.Values.Sum(), capacity.Values.Sum()),
            NoShow = Ratio(rows.Count(x => x.IsNoShow), rows.Count)
        });
    }
}
