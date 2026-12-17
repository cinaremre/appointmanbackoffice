using Rezervise.Application.Features.Appointments.Commands.CreateAppointment;
using MediatR;
using Rezervise.Application.Features.Appointments.Commands.RescheduleAppointment;
using Rezervise.Application.Features.Appointments.Queries.GetAvailableSlots;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public record SeriesInput(Guid? UserId, string? GuestFirstName, string? GuestLastName, string? GuestPhoneNumber, Guid ServiceId,
    Guid EmployeeId, DateTime StartsAt, string Frequency, int Interval = 1, int Occurrences = 4, DateTime? UntilDate = null);
public record MoveSeries(Guid AppointmentId, DateTime StartsAt, bool Following = false);
public record SeriesRequest(Guid BusinessId, Guid? Id = null, string? Action = null, SeriesInput? Input = null, string? Key = null, MoveSeries? Move = null) : IRequest<Result<object>>;

public sealed class SeriesHandler(CapacityScope scope, IUnitOfWork db, ISender sender, IDateTimeService clock)
    : IRequestHandler<SeriesRequest, Result<object>>
{
    public async Task<Result<object>> Handle(SeriesRequest q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, FeatureCodes.RecurringAppointments, ct, q.Input != null || q.Id != null);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var repo = db.Repository<RecurringAppointmentSeries>();
        if (q.Id is Guid id)
        {
            var existing = await repo.GetByIdAsync(id, ct);
            if (existing == null || existing.IsDeleted || existing.BusinessId != q.BusinessId) return Result<object>.Failure(Error.Forbidden());
            if (q.Move is { } move)
            {
                if (existing.Status != "Active" || move.StartsAt <= clock.UtcNow || move.StartsAt > clock.UtcNow.AddYears(1))
                    return Result<object>.Failure(Error.Conflict("Yalnızca etkin bir seride gelecekteki zaman seçilebilir."));
                var now = clock.UtcNow;
                var upcoming = await db.Repository<Appointment>().FindAsync(x => x.BusinessId == q.BusinessId && x.SeriesId == id && !x.IsDeleted &&
                    x.AppointmentDate > now && (x.Status == EnumAppointmentStatus.Pending || x.Status == EnumAppointmentStatus.Confirmed), ct);
                var anchor = upcoming.SingleOrDefault(x => x.Id == move.AppointmentId);
                if (anchor == null) return Result<object>.Failure(Error.NotFound("Randevu", move.AppointmentId.ToString()));
                var offset = move.StartsAt - anchor.AppointmentDate;
                var targets = upcoming.Where(x => x.Id == anchor.Id || move.Following && x.AppointmentDate > anchor.AppointmentDate)
                    .OrderBy(x => x.AppointmentDate).ToList();
                if (offset > TimeSpan.Zero) targets.Reverse();
                var changes = new List<object>();
                foreach (var item in targets)
                {
                    var target = item.AppointmentDate + offset;
                    var changed = await sender.Send(new RescheduleAppointmentCommand
                    {
                        AppointmentId = item.Id,
                        UserId = item.UserId ?? scope.Actor,
                        NewAppointmentDate = target,
                        RescheduledBy = scope.Actor.ToString()
                    }, ct);
                    changes.Add(new { item.Id, Date = target, changed.IsSuccess, changed.Error });
                }
                return Result<object>.Success(changes);
            }
            if (existing.Status == "Cancelled" || q.Action is not ("pause" or "resume" or "cancel"))
                return Result<object>.Failure(Error.Conflict("Seri durumu değiştirilemez."));
            existing.Status = q.Action switch { "pause" => "Paused", "resume" => "Active", _ => "Cancelled" };
            if (existing.Status == "Cancelled")
            {
                var now = clock.UtcNow;
                var upcoming = await db.Repository<Appointment>().FindAsync(a => a.BusinessId == q.BusinessId && a.SeriesId == id && a.AppointmentDate > now &&
                    !a.IsDeleted && (a.Status == EnumAppointmentStatus.Pending || a.Status == EnumAppointmentStatus.Confirmed), ct);
                foreach (var appointment in upcoming) appointment.Cancel("Seri iptal edildi", scope.Actor.ToString(), now);
            }
            await db.SaveChangesAsync(ct);
            return Result<object>.Success(existing.Id);
        }
        if (q.Input is not { } p)
            return Result<object>.Success(await repo.FindAsync(x => !x.IsDeleted && x.BusinessId == q.BusinessId, ct));
        if (p.Frequency is not ("Weekly" or "BiWeekly" or "Monthly") || p.Interval is < 1 or > 12 || p.Occurrences is < 1 or > 12 ||
            p.StartsAt <= clock.UtcNow || p.StartsAt > p.UntilDate || p.StartsAt > clock.UtcNow.AddYears(1) || q.Key?.Length > 100 ||
            (p.UserId == null && (string.IsNullOrWhiteSpace(p.GuestPhoneNumber) || string.IsNullOrWhiteSpace(p.GuestFirstName) || string.IsNullOrWhiteSpace(p.GuestLastName))))
            return Result<object>.Failure(Error.Validation("Seri aralığını, tekrar sayısını ve müşteri bilgilerini kontrol edin."));
        if (!await scope.ValidTargets(q.BusinessId, p.ServiceId, p.EmployeeId, ct)) return Result<object>.Failure(Error.Forbidden());
        var actor = scope.Actor;
        var key = string.IsNullOrWhiteSpace(q.Key) ? null : q.Key.Trim();
        var series = key == null ? null : (await repo.FindAsync(x => x.BusinessId == q.BusinessId && x.CreatedBy == actor && x.RequestKey == key, ct)).FirstOrDefault();
        if (series == null)
        {
            series = new RecurringAppointmentSeries
            {
                BusinessId = q.BusinessId,
                CreatedBy = actor,
                RequestKey = key,
                UserId = p.UserId,
                GuestFirstName = p.GuestFirstName,
                GuestLastName = p.GuestLastName,
                GuestPhoneNumber = p.GuestPhoneNumber,
                ServiceId = p.ServiceId,
                EmployeeId = p.EmployeeId,
                StartsAt = p.StartsAt,
                Frequency = p.Frequency,
                Interval = p.Interval,
                Occurrences = p.Occurrences,
                UntilDate = p.UntilDate
            };
            await repo.AddAsync(series, ct);
            await db.SaveChangesAsync(ct);
        }
        else if (series.Status != "Active" || series.UserId != p.UserId || series.ServiceId != p.ServiceId || series.EmployeeId != p.EmployeeId ||
            series.StartsAt != p.StartsAt || series.GuestPhoneNumber != p.GuestPhoneNumber || series.Interval != p.Interval ||
            series.Frequency != p.Frequency || series.Occurrences != p.Occurrences || series.UntilDate != p.UntilDate)
            return Result<object>.Failure(Error.Conflict("İstek anahtarı farklı bir seriye ait."));
        var created = new List<Guid>();
        var skipped = new List<object>();
        foreach (var date in series.Slots())
        {
            var result = await sender.Send(new CreateAppointmentCommand
            {
                RequesterId = actor,
                UserId = series.UserId,
                GuestFirstName = series.GuestFirstName,
                GuestLastName = series.GuestLastName,
                GuestPhoneNumber = series.GuestPhoneNumber,
                ServiceId = series.ServiceId,
                EmployeeId = series.EmployeeId,
                AppointmentDate = date,
                BusinessId = q.BusinessId,
                SeriesId = series.Id,
                IdempotencyKey = $"series-{series.Id:N}-{date.Ticks}"
            }, ct);
            if (result.IsSuccess) created.Add(result.Value);
            else
            {
                var slots = await sender.Send(new GetAvailableSlotsQuery
                {
                    BusinessId = q.BusinessId,
                    ServiceId = series.ServiceId,
                    EmployeeId = series.EmployeeId,
                    Date = date
                }, ct);
                var alternatives = slots.Value?.Where(x => x.IsAvailable && x.StartTime != date)
                    .OrderBy(x => Math.Abs((x.StartTime - date).TotalMinutes)).Take(3).Select(x => x.StartTime).ToArray();
                skipped.Add(new { Date = date, result.Error!.Code, result.Error.Message, Alternatives = alternatives });
                if (result.Error.Code != "CONFLICT") break;
            }
        }
        return Result<object>.Success(new { series.Id, Created = created, Skipped = skipped });
    }
}
