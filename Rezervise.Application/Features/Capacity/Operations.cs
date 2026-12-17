using MediatR;
using Rezervise.Application.Features.Appointments.Commands.CreateAppointment;
using Rezervise.Application.Features.Appointments.Queries.GetAvailableSlots;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public record WalkInInput(string Name, string? Phone, Guid? ServiceId, Guid? EmployeeId);
public record WalkInBooking(Guid EmployeeId, DateTime StartsAt);
public record QueueRequest(Guid BusinessId, Guid? Id = null, string? Action = null, WalkInInput? Input = null, WalkInBooking? Booking = null) : IRequest<Result<object>>;
public record ResourceInput(string Name, string Type, int Capacity, bool IsActive, Guid? ServiceId, int Quantity = 1);
public record ResourcesRequest(Guid BusinessId, Guid? Id = null, ResourceInput? Input = null, DateTime? Date = null) : IRequest<Result<object>>;
public record GroupLimit(Guid BusinessId, Guid ServiceId, int Capacity) : IRequest<Result<object>>;

public sealed class OperationsHandler(CapacityScope scope, IUnitOfWork db, IDateTimeService clock, ISender? sender = null)
    : IRequestHandler<QueueRequest, Result<object>>, IRequestHandler<ResourcesRequest, Result<object>>, IRequestHandler<GroupLimit, Result<object>>
{
    public async Task<Result<object>> Handle(GroupLimit q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, FeatureCodes.GroupBookings, ct, true);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var service = await db.Repository<Service>().GetByIdAsync(q.ServiceId, ct);
        if (service == null || service.IsDeleted || service.BusinessId != q.BusinessId) return Result<object>.Failure(Error.Forbidden());
        if (q.Capacity is < 1 or > 1000) return Result<object>.Failure(Error.Validation("Kapasite 1 ile 1000 arasında olmalıdır."));
        service.GroupCapacity = q.Capacity;
        await db.SaveChangesAsync(ct);
        return Result<object>.Success(q.Capacity);
    }

    public async Task<Result<object>> Handle(QueueRequest q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, FeatureCodes.WalkInQueue, ct);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var repo = db.Repository<WalkInEntry>();
        var now = clock.UtcNow;
        WalkInEntry? entry;
        if (q.Input is { } p)
        {
            if (string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 100 || p.Phone?.Length > 30)
                return Result<object>.Failure(Error.Validation("Ad veya telefon geçersiz."));
            if (!await scope.ValidTargets(q.BusinessId, p.ServiceId, p.EmployeeId, ct)) return Result<object>.Failure(Error.Forbidden());
            entry = new WalkInEntry
            {
                BusinessId = q.BusinessId,
                Name = p.Name.Trim(),
                Phone = p.Phone,
                ServiceId = p.ServiceId,
                EmployeeId = p.EmployeeId,
                JoinedAt = now
            };
            await repo.AddAsync(entry, ct);
        }
        else if (q.Id is Guid id)
        {
            entry = await repo.GetByIdAsync(id, ct);
            if (entry == null || entry.IsDeleted || entry.BusinessId != q.BusinessId) return Result<object>.Failure(Error.Forbidden());
            if (sender != null && q.Booking is { } booking)
            {
                var parts = entry.Name.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                if (entry.ServiceId is not Guid service || string.IsNullOrWhiteSpace(entry.Phone) || parts.Length < 2 ||
                    (entry.EmployeeId != null && entry.EmployeeId != booking.EmployeeId))
                    return Result<object>.Failure(Error.Validation("Ad, soyad, telefon ve hizmet gerekli. Personel tercihini kontrol edin."));
                var result = await sender.Send(new CreateAppointmentCommand
                {
                    BusinessId = q.BusinessId,
                    ServiceId = service,
                    EmployeeId = booking.EmployeeId,
                    AppointmentDate = booking.StartsAt,
                    GuestPhoneNumber = entry.Phone,
                    GuestFirstName = string.Join(" ", parts[..^1]),
                    GuestLastName = parts[^1],
                    RequesterId = scope.Actor,
                    WalkInId = id,
                    IdempotencyKey = "walkin-" + id.ToString("N")
                }, ct);
                return result.IsSuccess ? Result<object>.Success(result.Value) : Result<object>.Failure(result.Error!);
            }
            if (!entry.Advance(q.Action!, now)) return Result<object>.Failure(Error.Conflict("Sıra durumu uygun değil."));
        }
        else
        {
            var day = clock.ToUtc(clock.ToBusinessLocalTime(now).Date);
            var rows = await repo.FindAsync(x => x.BusinessId == q.BusinessId && !x.IsDeleted &&
                (x.JoinedAt >= day || x.Status == "Waiting" || x.Status == "Called"), ct);
            var average = rows.Where(x => x.CalledAt.HasValue).Select(x => (x.CalledAt!.Value - x.JoinedAt).TotalMinutes).DefaultIfEmpty().Average();
            var suggestions = new List<object>();
            if (sender != null)
            {
                var staff = await db.Repository<Employee>().FindAsync(x => x.BusinessId == q.BusinessId && !x.IsDeleted && x.IsActive && x.IsAvailableForBooking, ct);
                var cache = new Dictionary<(Guid, Guid), DateTime?>();
                foreach (var waiting in rows.Where(x => x.Status is "Waiting" or "Called" && x.ServiceId != null).OrderBy(x => x.JoinedAt).Take(20))
                {
                    var service = waiting.ServiceId!.Value;
                    foreach (var employee in staff.Where(x => waiting.EmployeeId == null || waiting.EmployeeId == x.Id))
                    {
                        if (!cache.TryGetValue((service, employee.Id), out var available))
                        {
                            var slots = await sender.Send(new GetAvailableSlotsQuery { BusinessId = q.BusinessId, EmployeeId = employee.Id, ServiceId = service, Date = now }, ct);
                            available = slots.Value?.FirstOrDefault(x => x.IsAvailable && x.StartTime > now)?.StartTime;
                            cache[(service, employee.Id)] = available;
                        }
                        if (available.HasValue) suggestions.Add(new
                        {
                            EntryId = waiting.Id,
                            EmployeeId = employee.Id,
                            Employee = employee.FirstName + " " + employee.LastName,
                            StartsAt = available.Value,
                            Minutes = Math.Ceiling((available.Value - now).TotalMinutes)
                        });
                    }
                }
            }
            return Result<object>.Success(new { Items = rows.OrderBy(x => x.JoinedAt), AverageMinutes = Math.Round(average, 1), Suggestions = suggestions });
        }
        await db.SaveChangesAsync(ct);
        return Result<object>.Success(entry.Id);
    }

    public async Task<Result<object>> Handle(ResourcesRequest q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, FeatureCodes.ResourceCapacity, ct, q.Id != null || q.Input != null);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var repo = db.Repository<Resource>();
        var links = db.Repository<ServiceResource>();
        if (q.Id == null && q.Input == null)
        {
            var resources = await repo.FindAsync(x => x.BusinessId == q.BusinessId && !x.IsDeleted, ct);
            var ids = resources.Select(x => x.Id).ToArray();
            var services = await links.FindAsync(x => ids.Contains(x.ResourceId) && !x.IsDeleted, ct);
            var start = clock.ToUtc(clock.ToBusinessLocalTime(q.Date ?? clock.UtcNow).Date);
            var end = start.AddDays(1);
            var appointments = await db.Repository<Appointment>().FindAsync(a => a.BusinessId == q.BusinessId && !a.IsDeleted && a.AppointmentDate < end && a.EndTime > start
                && a.Status != EnumAppointmentStatus.Cancelled && a.Status != EnumAppointmentStatus.NoShow, ct);
            var keys = appointments.Select(x => x.Id).ToArray();
            var allocations = await db.Repository<AppointmentResource>().FindAsync(x => ids.Contains(x.ResourceId) && keys.Contains(x.AppointmentId), ct);
            return Result<object>.Success(new
            {
                Resources = resources,
                Services = services,
                Calendar = allocations.Join(appointments,
                x => x.AppointmentId, a => a.Id, (x, a) => new { x.ResourceId, x.Quantity, a.AppointmentDate, a.EndTime })
            });
        }
        var resource = q.Id.HasValue ? await repo.GetByIdAsync(q.Id.Value, ct) : new Resource { BusinessId = q.BusinessId };
        if (resource == null || resource.BusinessId != q.BusinessId || resource.IsDeleted) return Result<object>.Failure(Error.Forbidden());
        if (q.Input is { } p)
        {
            if (string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 120 || p.Type is not ("Room" or "Chair" or "Equipment")
                || p.Capacity is < 1 or > 10000 || p.Quantity < 1 || p.Quantity > p.Capacity)
                return Result<object>.Failure(Error.Validation("Kaynak türü, ad veya kapasite geçersiz."));
            if (!await scope.ValidTargets(q.BusinessId, p.ServiceId, null, ct)) return Result<object>.Failure(Error.Forbidden());
            resource.Name = p.Name.Trim(); resource.Type = p.Type; resource.Capacity = p.Capacity; resource.IsActive = p.IsActive;
            if (!q.Id.HasValue) await repo.AddAsync(resource, ct);
            if (p.ServiceId is Guid service)
            {
                var link = (await links.FindAsync(x => x.ResourceId == resource.Id && x.ServiceId == service && !x.IsDeleted, ct)).FirstOrDefault();
                if (link == null) await links.AddAsync(new ServiceResource { ResourceId = resource.Id, ServiceId = service, Quantity = p.Quantity }, ct);
                else link.Quantity = p.Quantity;
            }
        }
        else
        {
            foreach (var link in await links.FindAsync(x => x.ResourceId == resource.Id && !x.IsDeleted, ct)) link.SoftDelete();
            resource.SoftDelete();
        }
        await db.SaveChangesAsync(ct);
        return Result<object>.Success(resource.Id);
    }
}
