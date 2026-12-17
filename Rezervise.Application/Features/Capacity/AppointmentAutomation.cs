using Rezervise.Application.Common.Services;
using Rezervise.Domain.Events.Appointment;
using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public sealed class AppointmentAutomation(IUnitOfWork db, IFeatureAccessService features, IDateTimeService clock)
    : INotificationHandler<DomainEventNotification>
{
    private async Task QueueEvent(Guid businessId, Guid appointmentId, string name, CancellationToken ct)
    {
        var business = await db.Repository<Business>().GetByIdAsync(businessId, ct);
        if (business is not { IsDeleted: false, IsActive: true } ||
            (!(business.SmsEnabled && await features.IsEnabledAsync(businessId, FeatureCodes.SmsReminder, ct))
            && !(business.WhatsAppEnabled && await features.IsEnabledAsync(businessId, FeatureCodes.WhatsAppReminder, ct)))) return;
        var logs = db.Repository<MessageLog>();
        if ((await logs.FindAsync(x => !x.IsDeleted && x.AppointmentId == appointmentId && x.Template == name && x.Channel == "Workflow", ct)).Any()) return;
        await logs.AddAsync(new MessageLog { BusinessId = businessId, AppointmentId = appointmentId, Channel = "Workflow", Template = name, Status = "Event" }, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(DomainEventNotification message, CancellationToken ct)
    {
        var now = clock.UtcNow;
        if (message.DomainEvent is AppointmentStatusChangedEvent changed)
        {
            var template = changed.NewStatus switch
            {
                EnumAppointmentStatus.Confirmed => "Confirmed",
                EnumAppointmentStatus.Cancelled => "Cancelled",
                EnumAppointmentStatus.NoShow => "NoShowFollowUp",
                EnumAppointmentStatus.Completed => "ReviewRequest",
                _ => null
            };
            if (template != null) await QueueEvent(changed.BusinessId, changed.AppointmentId, template, ct);
        }
        if (message.DomainEvent is AppointmentStatusChangedEvent { NewStatus: EnumAppointmentStatus.NoShow, UserId: Guid customer } missed)
        {
            var business = await db.Repository<Business>().GetByIdAsync(missed.BusinessId, ct);
            if (business is { AutoOffer: true, IsDeleted: false } && await features.IsEnabledAsync(business.Id, FeatureCodes.WaitlistAutomation, ct)
                && await db.Repository<Appointment>().GetByIdAsync(missed.AppointmentId, ct) is { EndTime: DateTime until } missedVisit && until > now)
            {
                await db.Repository<CalendarChange>().AddAsync(new CalendarChange
                {
                    BusinessId = business.Id,
                    EmployeeId = missedVisit.EmployeeId,
                    FromLocal = clock.ToBusinessLocalTime(now),
                    UntilLocal = clock.ToBusinessLocalTime(until)
                }, ct);
                await db.SaveChangesAsync(ct);
            }
            if (business is not { AutoBlacklist: true, NoShowThreshold: int limit, IsDeleted: false }) return;
            var count = (await db.Repository<Appointment>().FindAsync(x => x.BusinessId == business.Id && x.UserId == customer &&
                x.Status == EnumAppointmentStatus.NoShow && !x.IsDeleted, ct)).Count;
            var entries = db.Repository<BlacklistEntry>();
            if (count >= limit && !(await entries.FindAsync(x => x.BusinessId == business.Id && x.UserId == customer &&
                !x.IsDeleted && x.RemovedAt == null, ct)).Any())
            {
                await entries.AddAsync(new BlacklistEntry(customer, business.Id, count, "Gelmedi eşiği aşıldı"), ct);
                await db.SaveChangesAsync(ct);
            }
            return;
        }

        if (message.DomainEvent is not AppointmentEventBase evt) return;
        if (evt is AppointmentCancelledEvent or AppointmentRescheduledEvent)
        {
            if (evt is AppointmentCancelledEvent && await db.Repository<Appointment>().GetByIdAsync(evt.AppointmentId, ct) is { PriceRuleId: Guid ruleId }
                && await db.Repository<PriceRule>().GetByIdAsync(ruleId, ct) is { } price && price.BusinessId == evt.BusinessId)
            {
                price.Release();
                await db.SaveChangesAsync(ct);
            }
            // Önceki tarihin bağlantısı yeni tarihte kullanılmamalıdır.
            if (evt is AppointmentRescheduledEvent)
            {
                var tokens = await db.Repository<ConfirmationToken>().FindAsync(x => x.AppointmentId == evt.AppointmentId && !x.IsDeleted, ct);
                foreach (var token in tokens) token.SoftDelete();
                var logs = await db.Repository<MessageLog>().FindAsync(x => x.AppointmentId == evt.AppointmentId && !x.IsDeleted, ct);
                foreach (var log in logs.Where(x => x.Channel == "Workflow" || x.Status == "Event"))
                    log.SoftDelete();
                await db.SaveChangesAsync(ct);
                await QueueEvent(evt.BusinessId, evt.AppointmentId, "Rescheduled", ct);
            }
            var start = evt is AppointmentRescheduledEvent moved ? moved.OldDate : evt.AppointmentDate;
            if (start <= now || await db.Repository<Business>().GetByIdAsync(evt.BusinessId, ct) is not { AutoOffer: true, IsDeleted: false }
                || !await features.IsEnabledAsync(evt.BusinessId, FeatureCodes.WaitlistAutomation, ct)) return;
            var slots = db.Repository<ReleasedSlot>();
            if ((await slots.FindAsync(x => x.BusinessId == evt.BusinessId && x.SlotStart == start && x.EmployeeId == evt.EmployeeId && !x.Closed, ct)).Any()) return;
            await slots.AddAsync(new ReleasedSlot { BusinessId = evt.BusinessId, ServiceId = evt.ServiceId, EmployeeId = evt.EmployeeId, SlotStart = start }, ct);
            await db.SaveChangesAsync(ct);
        }
        if (evt is AppointmentCompletedEvent)
        {
            var business = await db.Repository<Business>().GetByIdAsync(evt.BusinessId, ct);
            if (business is not { IsDeleted: false }) return;
            var appointment = await db.Repository<Appointment>().GetByIdAsync(evt.AppointmentId, ct);
            if (appointment == null || appointment.BusinessId != business.Id) return;
            Guid? saleLineId = null;
            if (business.DraftSaleOnCompletion && await features.IsEnabledAsync(business.Id, FeatureCodes.CashManagement, ct))
            {
                var result = await CustomerOperations.CreateDraft(db, appointment, now, ct);
                if (result.IsSuccess)
                {
                    var sale = await db.Repository<Sale>().GetByIdAsync((Guid)result.Value!, ct);
                    saleLineId = sale?.Lines.Single().Id;
                }
            }
            if (appointment.FinalPrice is decimal total && total > 0 &&
                await features.IsEnabledAsync(business.Id, FeatureCodes.CommissionManagement, ct) &&
                !(await db.Repository<CommissionAccrual>().FindAsync(x => x.BusinessId == business.Id && x.AppointmentId == appointment.Id &&
                    !x.IsDeleted && x.Status != EnumCommissionAccrualStatus.Reversed, ct)).Any())
            {
                var rules = await db.Repository<CommissionRule>().FindAsync(x => x.BusinessId == business.Id && x.IsActive && !x.IsDeleted
                    && x.ProductId == null && (x.EmployeeId == null || x.EmployeeId == evt.EmployeeId) && (x.ServiceId == null || x.ServiceId == evt.ServiceId), ct);
                var rule = rules.Where(x => x.IsEffectiveAt(now)).OrderByDescending(x => x.EmployeeId.HasValue)
                    .ThenByDescending(x => x.ServiceId.HasValue).ThenByDescending(x => x.EffectiveFrom).FirstOrDefault();
                if (rule != null)
                    await db.Repository<CommissionAccrual>().AddAsync(new CommissionAccrual(business.Id, evt.EmployeeId,
                        rule.Id, total, rule.Calculate(total), now, saleLineId)
                    { AppointmentId = appointment.Id }, ct);
            }
            await db.SaveChangesAsync(ct);
        }
    }
}
