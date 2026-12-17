using Rezervise.Domain.Availability;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public sealed class PublicAvailability(IUnitOfWork db, BookingCapacity capacity, IDateTimeService clock)
{
    public async Task<DateTime?> First(Guid businessId, IEnumerable<Service> services, int days, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = clock.ToBusinessLocalTime(now).Date;
        var end = today.AddDays(days);
        var business = await db.Repository<Business>().GetByIdWithIncludesAsync(businessId, ct, x => x.WorkingHours, x => x.SpecialClosures);
        if (business is not { IsActive: true, IsDeleted: false }) return null;
        var staff = await db.Repository<Employee>().FindWithIncludesAsync(x => x.BusinessId == businessId && x.IsActive && x.IsAvailableForBooking &&
            !x.IsDeleted, ["EmployeeServices", "WorkingHours", "TimeOffs"], ct);
        var ids = staff.Select(x => x.Id).ToArray();
        if (ids.Length == 0) return null;
        var hours = await db.Repository<EmployeeSpecialWorkingHour>().FindAsync(x => ids.Contains(x.EmployeeId) && !x.IsDeleted &&
            x.Date >= today && x.Date < end, ct);
        var startUtc = clock.ToUtc(today.AddDays(-1));
        var endUtc = clock.ToUtc(end);
        var bookings = (await db.Repository<Appointment>().FindAsync(x => x.BusinessId == businessId && !x.IsDeleted &&
            x.Status != EnumAppointmentStatus.Cancelled && x.Status != EnumAppointmentStatus.NoShow &&
            x.AppointmentDate >= startUtc && x.AppointmentDate < endUtc, ct)).ToLookup(x => x.EmployeeId);
        var resources = new Dictionary<Guid, Func<DateTime, DateTime, int>>();
        var limits = new Dictionary<Guid, int>();
        var active = services.Where(s => s.IsActive && !s.IsDeleted && s.BusinessId == businessId && s.DurationInMinutes > 0).ToArray();
        for (var day = today; day < end; day = day.AddDays(1))
        {
            DateTime? first = null;
            foreach (var person in staff)
            {
                var work = AvailabilityPolicy.ResolveEffectiveDay(business, person, hours.FirstOrDefault(x => x.Date == day && x.EmployeeId == person.Id), day);
                if (work == null) continue;
                foreach (var service in active.Where(s => person.CanProvideService(s.Id)))
                {
                    var duration = service.DurationInMinutes;
                    for (var t = day.Add(work.StartTime); t.AddMinutes(duration) <= day.Add(work.EndTime); t = t.AddMinutes(15))
                    {
                        var until = t.AddMinutes(duration);
                        var instant = clock.ToUtc(t);
                        if (instant >= first) break;
                        if (instant < now || !work.Covers(t, until) || business.IsClosedBySpecialClosure(t, until) || person.IsOnApprovedTimeOff(t, until)) continue;
                        if (!limits.ContainsKey(service.Id))
                        {
                            limits[service.Id] = await capacity.Limit(service, ct);
                            resources[service.Id] = await capacity.ResourceSeats(service, startUtc, endUtc, ct);
                        }
                        var finish = clock.ToUtc(until);
                        if (BookingCapacity.Seats(bookings[person.Id], service.Id, instant, finish, business.AppointmentBufferMinutes, limits[service.Id]) < 1 ||
                            resources[service.Id](instant, finish) < 1) continue;
                        first = instant;
                        break;
                    }
                }
            }
            if (first != null) return first;
        }
        return null;
    }
}
