using Rezervise.Application.Common.Models;
using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public sealed class ReengagementSweep(IUnitOfWork db, IFeatureAccessService access, IDateTimeService clock,
    Rebooking permissions, IEmailQueue email)
{
    public async Task Run(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var soon = now.AddDays(2);
        var trials = await db.Repository<FeatureTrial>().FindAsync(x => !x.IsDeleted && x.EndsAt > now && x.EndsAt <= soon && x.RemindedAt == null, ct);
        foreach (var trial in trials)
        {
            var tenant = await db.Repository<Business>().GetByIdAsync(trial.BusinessId, ct);
            var feature = await db.Repository<FeatureDefinition>().GetByIdAsync(trial.FeatureId, ct);
            if (tenant is not { IsDeleted: false, IsActive: true } || feature == null ||
                (await access.GetAsync(tenant.Id, feature.Code, ct)).TrialId != trial.Id) continue;
            var owner = await db.Repository<User>().GetByIdAsync(tenant.OwnerId, ct);
            if (owner is not { IsDeleted: false, Email: not null }) continue;
            var text = $"{feature.Name} denemesi {clock.ToBusinessLocalTime(trial.EndsAt):dd.MM.yyyy HH:mm} tarihinde sona erecek. Otomatik ücret alınmaz.";
            if (email.TryEnqueue(new EmailMessage
            {
                To = owner.Email,
                Subject = "Eklenti denemeniz sona eriyor",
                TextBody = text,
                HtmlBody = System.Net.WebUtility.HtmlEncode(text)
            })) trial.RemindedAt = now;
        }
        await db.SaveChangesAsync(ct);
        var rules = await db.Repository<BusinessReengagementRule>().FindAsync(x => !x.IsDeleted && x.IsEnabled, ct);
        foreach (var group in rules.GroupBy(x => x.BusinessId))
        {
            var id = group.Key;
            if (!await access.IsEnabledAsync(id, FeatureCodes.ReengagementAutomation, ct)) continue;
            var business = await db.Repository<Business>().GetByIdAsync(id, ct);
            if (business is not { IsActive: true, IsApproved: true, IsDeleted: false }) continue;
            var histories = await db.Repository<CustomerServiceHistory>().FindAsync(x => x.BusinessId == id && !x.IsDeleted, ct);
            foreach (var h in histories)
            {
                var rule = group.Where(x => x.ServiceId == null || x.ServiceId == h.ServiceId).OrderByDescending(x => x.ServiceId.HasValue).FirstOrDefault();
                if (rule == null || h.LastCompletedAt.AddDays(rule.IntervalDays - rule.LeadDays) > now ||
                    !await permissions.CanEmail(id, h.CustomerId, ct)) continue;
                var customer = await db.Repository<User>().GetByIdAsync(h.CustomerId, ct);
                if (customer is not { IsDeleted: false, Email: not null }) continue;
                var service = await db.Repository<Service>().GetByIdAsync(h.ServiceId, ct);
                if (service == null || service.BusinessId != id || !service.IsActive || service.IsDeleted) continue;
                var attempt = await db.ExecuteInTransactionAsync(async token =>
                {
                    var bookings = await db.Repository<Appointment>().FindAsync(x => x.BusinessId == id && x.UserId == h.CustomerId && !x.IsDeleted &&
                        x.ServiceId == h.ServiceId && x.AppointmentDate > now && (x.Status == EnumAppointmentStatus.Pending || x.Status == EnumAppointmentStatus.Confirmed), token);
                    if (bookings.Count > 0) return null;
                    var attempts = db.Repository<ReengagementAttempt>();
                    var past = await attempts.FindAsync(x => x.BusinessId == id && x.CustomerId == h.CustomerId && !x.IsDeleted &&
                        x.ServiceId == h.ServiceId && x.TriggeredAt >= h.LastCompletedAt, token);
                    if (past.Count >= rule.MaxMessagesPerCycle || past.Any(x => x.TriggeredAt.AddDays(Math.Max(rule.CooldownDays, 1)) > now)) return null;
                    var quota = await access.EnsureAndConsumeAsync(id, FeatureCodes.ReengagementAutomation, 1, token);
                    if (quota.IsFailure) return null;
                    var code = $"reactivate-{rule.Id:N}-{now:yyyyMM}";
                    var campaigns = db.Repository<MarketingCampaign>();
                    if (!(await campaigns.FindAsync(x => x.BusinessId == id && !x.IsDeleted && x.ExternalCampaignId == code, token)).Any())
                        await campaigns.AddAsync(new MarketingCampaign(id, $"Geri kazanım {now:yyyy-MM}", EnumCampaignChannel.Direct, code, now), token);
                    var record = new ReengagementAttempt(id, h.CustomerId, h.ServiceId, rule.Id, now);
                    await attempts.AddAsync(record, token);
                    return record;
                }, System.Data.IsolationLevel.Serializable, ct);
                if (attempt == null) continue;
                var body = rule.TemplateMessage.Replace("{{CustomerName}}", customer.FirstName)
                    .Replace("{{ServiceName}}", service.Name).Replace("{{BusinessName}}", business.Name);
                if (email.TryEnqueue(new EmailMessage
                {
                    To = customer.Email,
                    Subject = "Yeniden randevu önerisi",
                    TextBody = body,
                    HtmlBody = System.Net.WebUtility.HtmlEncode(body)
                })) attempt.MarkNotified();
                else attempt.MarkSuppressed();
                await db.SaveChangesAsync(ct);
            }
        }
    }
}
