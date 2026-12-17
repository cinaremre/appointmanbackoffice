using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public sealed class BookingCapacity(IUnitOfWork db, IFeatureAccessService access, IDateTimeService clock)
{
    public async Task<PriceRule?> RuleAsync(Guid business, Guid service, Guid employee, DateTime slot, CancellationToken ct)
    {
        if (!await access.IsEnabledAsync(business, FeatureCodes.DynamicPricing, ct)) return null;
        var rules = await db.Repository<PriceRule>().FindAsync(x => x.BusinessId == business && x.IsActive && !x.IsDeleted, ct);
        var local = clock.ToBusinessLocalTime(slot);
        var now = clock.UtcNow;
        return rules.Where(x => x.Matches(service, employee, slot, local, now))
            .OrderByDescending(x => x.Priority).ThenBy(x => x.Id).FirstOrDefault();
    }

    public async Task<Func<DateTime, PriceRule?>> Prices(Service service, Guid employee, CancellationToken ct)
    {
        if (!await access.IsEnabledAsync(service.BusinessId, FeatureCodes.DynamicPricing, ct)) return _ => null;
        var rules = (await db.Repository<PriceRule>().FindAsync(r => r.BusinessId == service.BusinessId && r.IsActive && !r.IsDeleted, ct))
            .OrderByDescending(x => x.Priority).ThenBy(x => x.Id).ToArray();
        var now = clock.UtcNow;
        return slot => rules.FirstOrDefault(x => x.Matches(service.Id, employee, slot, clock.ToBusinessLocalTime(slot), now));
    }

    public async Task<int> Limit(Service service, CancellationToken ct) =>
        service.GroupCapacity > 1 && await access.IsEnabledAsync(service.BusinessId, FeatureCodes.GroupBookings, ct)
            ? service.GroupCapacity : 1;

    public static int Seats(IEnumerable<Appointment> rows, Guid service, DateTime start, DateTime end, int buffer, int limit)
    {
        var remaining = limit;
        foreach (var a in rows)
        {
            if (a.IsDeleted || a.Status is EnumAppointmentStatus.Cancelled or EnumAppointmentStatus.NoShow) continue;
            var until = a.EndTime ?? a.AppointmentDate.Add(end - start);
            if (a.AppointmentDate >= end.AddMinutes(buffer) || until.AddMinutes(buffer) <= start) continue;
            if (a.ServiceId != service || a.AppointmentDate != start || until != end || remaining <= a.GroupSize) return 0;
            remaining -= a.GroupSize;
        }
        return remaining;
    }

    public async Task<bool> CanShare(Service service, Guid employee, DateTime start, DateTime end, int buffer,
        int size, Guid? exclude, Guid? customer, CancellationToken ct)
    {
        var limit = await Limit(service, ct);
        if (limit <= 1 || size < 1 || size > limit) return false;
        var until = end.AddMinutes(buffer);
        var since = start.AddMinutes(-buffer);
        var rows = await db.Repository<Appointment>().FindAsync(x => x.EmployeeId == employee && x.BusinessId == service.BusinessId &&
            !x.IsDeleted && (exclude == null || x.Id != exclude) && x.Status != EnumAppointmentStatus.Cancelled &&
            x.Status != EnumAppointmentStatus.NoShow && x.AppointmentDate < until &&
            (x.EndTime ?? x.AppointmentDate.AddMinutes(service.DurationInMinutes)) > since, ct);
        return rows.Count > 0 && !(customer.HasValue && rows.Any(x => x.UserId == customer)) &&
            Seats(rows, service.Id, start, end, buffer, limit) >= size;
    }

    public async Task<Func<DateTime, DateTime, int>> ResourceSeats(Service service, DateTime from, DateTime to, CancellationToken ct)
    {
        if (!await access.IsEnabledAsync(service.BusinessId, FeatureCodes.ResourceCapacity, ct)) return (_, _) => int.MaxValue;
        var requirements = await db.Repository<ServiceResource>().FindAsync(x => x.ServiceId == service.Id && !x.IsDeleted, ct);
        var checks = new List<Func<DateTime, DateTime, int>>();
        foreach (var need in requirements)
        {
            var resource = await db.Repository<Resource>().GetByIdAsync(need.ResourceId, ct);
            if (resource == null || resource.IsDeleted || !resource.IsActive || resource.BusinessId != service.BusinessId || need.Quantity < 1)
                return (_, _) => 0;
            var ids = (await db.Repository<Appointment>().FindAsync(a => a.BusinessId == service.BusinessId &&
                !a.IsDeleted && a.Status != EnumAppointmentStatus.Cancelled && a.Status != EnumAppointmentStatus.NoShow &&
                a.AppointmentDate < to && a.EndTime > from, ct)).ToDictionary(x => x.Id);
            var keys = ids.Keys.ToArray();
            var links = await db.Repository<AppointmentResource>().FindAsync(x => x.ResourceId == need.ResourceId && !x.IsDeleted && keys.Contains(x.AppointmentId), ct);
            var times = links.Select(x => (Start: ids[x.AppointmentId].AppointmentDate, End: ids[x.AppointmentId].EndTime!.Value, x.Quantity)).ToList();
            checks.Add((start, end) => (int)Math.Max(0, (resource.Capacity - Peak(times.Where(x => x.Start < end && x.End > start))) / need.Quantity));
        }
        return (start, end) => checks.Select(check => check(start, end)).DefaultIfEmpty(int.MaxValue).Min();
    }

    // Yalnızca randevu oluşturmanın Serializable işlemi içinde çağrılır.
    public async Task<Error?> ReserveAsync(Appointment appointment, Service service, int size, Guid? seriesId, CancellationToken ct)
    {
        var business = appointment.BusinessId;
        if (size < 1) return Error.Validation("Kişi sayısı pozitif olmalıdır.");
        if (size > 1 && !await access.IsEnabledAsync(business, FeatureCodes.GroupBookings, ct))
            return FeatureErrors.NotEnabled(FeatureCodes.GroupBookings);
        if (size > service.GroupCapacity) return Error.Conflict("Grup kapasitesi aşıldı.");
        if (await Limit(service, ct) > 1) appointment.MarkGroupSession();
        var allocations = new List<AppointmentResource>();
        if (await access.IsEnabledAsync(business, FeatureCodes.ResourceCapacity, ct))
        {
            var requirements = await db.Repository<ServiceResource>().FindAsync(x => x.ServiceId == service.Id && !x.IsDeleted, ct);
            foreach (var need in requirements.OrderBy(x => x.ResourceId))
            {
                var resource = await db.Repository<Resource>().GetByIdAsync(need.ResourceId, ct);
                if (resource is null || resource.BusinessId != business || resource.IsDeleted || !resource.IsActive)
                    return Error.Conflict("Gerekli kaynak kullanılamıyor.");
                var reserved = await db.Repository<AppointmentResource>().FindAsync(x => x.ResourceId == need.ResourceId && !x.IsDeleted, ct);
                var ids = reserved.Select(x => x.AppointmentId).ToArray();
                var conflicts = await db.Repository<Appointment>().FindAsync(a => a.BusinessId == business && !a.IsDeleted
                    && ids.Contains(a.Id) && a.Status != EnumAppointmentStatus.Cancelled && a.Status != EnumAppointmentStatus.NoShow
                    && a.AppointmentDate < appointment.EndTime && a.EndTime > appointment.AppointmentDate, ct);
                var quantities = reserved.ToDictionary(x => x.AppointmentId, x => x.Quantity);
                var peak = Peak(conflicts.Select(a => (a.AppointmentDate, a.EndTime!.Value, quantities[a.Id])));
                if (peak + (long)need.Quantity * size > resource.Capacity) return Error.Conflict("Kaynak kapasitesi aşıldı.");
                allocations.Add(new AppointmentResource { ResourceId = need.ResourceId, AppointmentId = appointment.Id, Quantity = need.Quantity * size });
            }
        }
        var rule = service.PriceAmount.HasValue
            ? await RuleAsync(business, service.Id, appointment.EmployeeId, appointment.AppointmentDate, ct) : null;
        appointment.Snapshot(service.PriceAmount, service.PriceCurrency, size, rule, seriesId);
        rule?.Apply();
        foreach (var item in allocations) await db.Repository<AppointmentResource>().AddAsync(item, ct);
        return null;
    }

    public async Task<bool> CanMoveAsync(Appointment appointment, DateTime start, DateTime end, CancellationToken ct)
    {
        if (!await access.IsEnabledAsync(appointment.BusinessId, FeatureCodes.ResourceCapacity, ct)) return true;
        var links = db.Repository<AppointmentResource>();
        var reserved = await links.FindAsync(x => x.AppointmentId == appointment.Id && !x.IsDeleted, ct);
        foreach (var item in reserved)
        {
            var resource = await db.Repository<Resource>().GetByIdAsync(item.ResourceId, ct);
            if (resource == null || !resource.IsActive || resource.IsDeleted || resource.BusinessId != appointment.BusinessId) return false;
            var other = await links.FindAsync(x => x.ResourceId == item.ResourceId && x.AppointmentId != appointment.Id && !x.IsDeleted, ct);
            var quantities = other.ToDictionary(x => x.AppointmentId, x => x.Quantity);
            var ids = quantities.Keys.ToArray();
            var occupied = await db.Repository<Appointment>().FindAsync(x => ids.Contains(x.Id) && x.BusinessId == appointment.BusinessId &&
                !x.IsDeleted && x.AppointmentDate < end && x.EndTime > start && x.Status != EnumAppointmentStatus.Cancelled && x.Status != EnumAppointmentStatus.NoShow, ct);
            if (Peak(occupied.Select(x => (x.AppointmentDate, x.EndTime!.Value, quantities[x.Id]))) + item.Quantity > resource.Capacity) return false;
        }
        return true;
    }

    public static int Peak(IEnumerable<(DateTime Start, DateTime End, int Quantity)> intervals)
    {
        var peak = 0;
        var used = 0;
        foreach (var change in intervals.SelectMany(i => new[] { (i.Start, i.Quantity), (i.End, -i.Quantity) })
                     .OrderBy(x => x.Item1).ThenBy(x => x.Item2))
            peak = Math.Max(peak, used += change.Item2);
        return peak;
    }
}
