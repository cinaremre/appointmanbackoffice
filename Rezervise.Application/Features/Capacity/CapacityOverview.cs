using MediatR;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Appointments.Queries.GetAvailableSlots;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public record CapacityOverview(Guid BusinessId, int Offset = 0) : IRequest<Result<object>>;
public record Opening(Guid EmployeeId, string Employee, Guid ServiceId, string Service, DateTime Start, DateTime End, decimal? Price, string? Currency, int Candidates);
public sealed class OverviewHandler(CapacityScope scope, IUnitOfWork db, ISender sender, IDateTimeService clock) : IRequestHandler<CapacityOverview, Result<object>>
{
    public static IReadOnlyList<Opening> Pick(IEnumerable<Opening> options, int buffer = 0)
    {
        var choices = new List<Opening>();
        foreach (var byEmployee in options.GroupBy(x => x.EmployeeId))
        {
            var end = DateTime.MinValue;
            foreach (var option in byEmployee.OrderBy(x => x.End).ThenByDescending(x => x.Candidates).ThenByDescending(x => x.Price))
            {
                if (option.Start < end || option.Start >= option.End) continue;
                choices.Add(option);
                end = option.End.AddMinutes(Math.Max(0, buffer));
            }
        }
        return choices.OrderBy(x => x.Start).ToArray();
    }

    public async Task<Result<object>> Handle(CapacityOverview q, CancellationToken ct)
    {
        var check = await scope.Check(q.BusinessId, FeatureCodes.AdvancedReporting, ct, true);
        if (check.IsFailure) return Result<object>.Failure(check.Error!);
        if (q.Offset is < 0 or > 7) return Result<object>.Failure(Error.Validation("İlk sekiz günden birini seçin."));
        var id = q.BusinessId;
        var day = clock.ToUtc(clock.ToBusinessLocalTime(clock.UtcNow).Date.AddDays(q.Offset));
        var next = day.AddDays(1);
        var staff = await db.Repository<Employee>().FindWithIncludesAsync(e => e.BusinessId == id && e.IsActive && !e.IsDeleted && e.IsAvailableForBooking, ["EmployeeServices"], ct);
        var services = (await db.Repository<Service>().FindAsync(s => s.BusinessId == id && !s.IsDeleted && s.IsActive, ct)).ToDictionary(s => s.Id);
        var queue = await db.Repository<WaitlistEntry>().FindAsync(x => x.BusinessId == id && x.Status == EnumWaitlistEntryStatus.Active && !x.IsDeleted, ct);
        var rows = await db.Repository<Appointment>().FindAsync(x => x.BusinessId == id && !x.IsDeleted && x.AppointmentDate >= day && x.AppointmentDate < next, ct);
        var matching = new List<Opening>();
        foreach (var e in staff)
            foreach (var key in e.EmployeeServices.Where(x => x.IsActive && !x.IsDeleted).Select(x => x.ServiceId).Distinct())
            {
                if (!services.TryGetValue(key, out var service)) continue;
                var slots = await sender.Send(new GetAvailableSlotsQuery { BusinessId = id, EmployeeId = e.Id, ServiceId = key, Date = day }, ct);
                if (slots.IsFailure) continue;
                foreach (var slot in slots.Value!.Where(x => x.IsAvailable))
                {
                    var candidates = queue.Count(x => x.ServiceId == key && (x.PreferredEmployeeId == null || x.PreferredEmployeeId == e.Id) && x.MatchesSlot(slot.StartTime));
                    matching.Add(new Opening(e.Id, e.FirstName + " " + e.LastName, key, service.Name, slot.StartTime, slot.EndTime, slot.FinalPrice, slot.Currency, candidates));
                }
            }
        var options = Pick(matching, check.Value!.AppointmentBufferMinutes);
        var now = clock.UtcNow;
        var overdue = now.AddDays(-60);
        var histories = await db.Repository<CustomerServiceHistory>().FindAsync(h => !h.IsDeleted && h.BusinessId == id, ct);
        var dormant = histories.GroupBy(h => h.CustomerId).Count(g => g.Max(x => x.LastCompletedAt) < overdue);
        return Result<object>.Success(new
        {
            Pending = rows.Count(x => x.Status == EnumAppointmentStatus.Pending && x.AppointmentDate > now),
            Dormant = dormant,
            Options = options,
            FreeMinutes = options.Sum(x => (x.End - x.Start).TotalMinutes),
            Potential = options.Where(x => x.Price != null).GroupBy(x => x.Currency).Select(g => new { Currency = g.Key, Amount = g.Sum(x => x.Price) })
        });
    }
}
