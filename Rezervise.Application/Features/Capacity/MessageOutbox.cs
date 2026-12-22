using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using System.Data;
using System.Security.Cryptography;

namespace Rezervise.Application.Features.Capacity;

public sealed partial class Messaging
{
    public static string PhoneKey(string number) => Digest(new string(number.Where(char.IsAsciiDigit).ToArray()).TrimStart('0') is { Length: 10 } local
        ? "90" + local : new string(number.Where(char.IsAsciiDigit).ToArray()).TrimStart('0'));

    private async Task<bool> Blocked(MessageLog row, CancellationToken ct)
    {
        var key = PhoneKey(row.To);
        if ((await db.Repository<PhoneOptOut>().FindAsync(x => x.BusinessId == row.BusinessId && x.Channel == row.Channel &&
            x.PhoneHash == key && !x.IsDeleted, ct)).Any()) return true;
        if (row.RecipientId is not Guid id) return row.Marketing;
        var channel = Enum.Parse<EnumConsentChannel>(row.Channel);
        var purpose = row.Marketing ? EnumConsentPurpose.Marketing : EnumConsentPurpose.Transactional;
        return (await db.Repository<CommunicationSuppression>().FindAsync(x => x.BusinessId == row.BusinessId &&
            x.CustomerId == id && x.Channel == channel && !x.IsDeleted, ct)).Any() ||
            !(await db.Repository<CustomerCommunicationPreference>().FindAsync(x => x.BusinessId == row.BusinessId &&
            x.CustomerId == id && x.Channel == channel && x.Purpose == purpose && x.IsAllowed && !x.IsDeleted, ct)).Any();
    }

    internal async Task Release(MessageLog row, CancellationToken ct)
    {
        if (row.Released || row.UsagePeriod == null) return;
        if (row.TrialId is Guid trialId)
        {
            var trial = await db.Repository<FeatureTrial>().GetByIdAsync(trialId, ct);
            if (trial != null && trial.BusinessId == row.BusinessId && trial.Used > 0) trial.Used--;
            row.Payload = null;
            row.Released = true;
            return;
        }
        var code = Code(row.Channel);
        var feature = (await db.Repository<FeatureDefinition>().FindAsync(x => x.Code == code && !x.IsDeleted, ct)).FirstOrDefault();
        if (feature != null)
        {
            var usage = (await db.Repository<FeatureUsage>().FindAsync(x => x.BusinessId == row.BusinessId &&
                x.FeatureId == feature.Id && x.UsagePeriod == row.UsagePeriod && !x.IsDeleted, ct)).SingleOrDefault();
            if (usage is { UsedQuantity: > 0 }) usage.SetUsedQuantity(usage.UsedQuantity - 1);
        }
        row.Released = true;
        row.Payload = null;
    }

    private async Task ProcessEvents(CancellationToken ct)
    {
        var logs = db.Repository<MessageLog>();
        var events = await logs.FindAsync(x => !x.IsDeleted && x.Status == "Event" && x.AppointmentId != null, ct);
        foreach (var row in events.OrderBy(x => x.CreatedAt).Take(100))
        {
            var a = await db.Repository<Appointment>().GetByIdAsync(row.AppointmentId!.Value, ct);
            var b = await db.Repository<Business>().GetByIdAsync(row.BusinessId, ct);
            if (a == null || a.IsDeleted || b is not { IsActive: true, IsDeleted: false } || a.BusinessId != b.Id)
            {
                row.Status = "Skipped";
                continue;
            }
            var customer = a.UserId is Guid id ? await db.Repository<User>().GetByIdAsync(id, ct) : null;
            var service = await db.Repository<Service>().GetByIdAsync(a.ServiceId, ct);
            var staff = await db.Repository<Employee>().GetByIdAsync(a.EmployeeId, ct);
            foreach (var channel in new[] { "Sms", "WhatsApp" })
            {
                if (!(channel == "Sms" ? b.SmsEnabled : b.WhatsAppEnabled) || !await features.IsEnabledAsync(b.Id, Code(channel), ct)) continue;
                if ((await logs.FindAsync(x => x.AppointmentId == a.Id && x.SlotDate == a.AppointmentDate && x.Channel == channel && x.Template == row.Template && !x.IsDeleted, ct)).Any()) continue;
                var custom = (await db.Repository<MessageTemplate>().FindAsync(t => t.BusinessId == b.Id && t.Channel == channel && t.Name == row.Template && !t.IsDeleted, ct)).FirstOrDefault();
                var text = (custom?.Text ?? Defaults[row.Template]).Replace("{ad}", customer?.FirstName ?? a.GuestFirstName)
                    .Replace("{işletme}", b.Name).Replace("{personel}", staff?.FirstName).Replace("{hizmet}", service?.Name)
                    .Replace("{tarih}", clock.ToBusinessLocalTime(a.AppointmentDate).ToString("dd.MM.yyyy HH:mm"));
                await Deliver(b, customer, a, channel, row.Template, text, ct, row.Template is "NoShowFollowUp" or "ReviewRequest", true);
            }
            row.Status = "Processed";
            await db.SaveChangesAsync(ct);
        }
        await db.SaveChangesAsync(ct);
    }

    internal async Task Drain(CancellationToken ct)
    {
        var now = clock.UtcNow;
        await ProcessEvents(ct);
        var due = await db.Repository<MessageLog>().FindAsync(x => !x.IsDeleted && x.DueAt <= now &&
            (x.Status == "Queued" || x.Status == "Retry" || x.Status == "Sending"), ct);
        foreach (var row in due.OrderBy(x => x.DueAt).Take(100))
            await Dispatch(row, ct);
    }

    private async Task<Result<object>> Dispatch(MessageLog row, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var claimed = await db.ExecuteInTransactionAsync(async token =>
        {
            if (row.Status == "Sending")
            {
                row.Status = "Unknown";
                row.Error = "Gönderim kesildi. Sağlayıcı kaydını kontrol edin.";
                row.Payload = null;
                return false;
            }
            if (row.Status is not ("Queued" or "Retry") || row.Payload == null || row.DueAt > now) return false;
            var b = await db.Repository<Business>().GetByIdAsync(row.BusinessId, token);
            var stale = false;
            if (row.AppointmentId is Guid aid)
            {
                var appointment = await db.Repository<Appointment>().GetByIdAsync(aid, token);
                stale = appointment == null || appointment.IsDeleted || appointment.BusinessId != row.BusinessId ||
                    appointment.AppointmentDate != row.SlotDate ||
                    (row.Template is "Reminder" or "ConfirmationRequest" or "Confirmed" or "Rescheduled" &&
                     (appointment.AppointmentDate <= now || appointment.Status is not (EnumAppointmentStatus.Pending or EnumAppointmentStatus.Confirmed)));
            }
            if (row.ValidUntil <= now || stale || b is not { IsActive: true, IsDeleted: false } || !await features.IsEnabledAsync(row.BusinessId, Code(row.Channel), token)
                || (row.Template != "Test" && !(row.Channel == "Sms" ? b.SmsEnabled : b.WhatsAppEnabled))
                || await Blocked(row, token))
            {
                row.Status = "Skipped";
                await Release(row, token);
                return false;
            }
            row.Status = "Sending";
            row.Attempts++;
            row.DueAt = now.AddMinutes(10);
            await db.SaveChangesAsync(token);
            return true;
        }, IsolationLevel.Serializable, ct);
        if (!claimed) return Result<object>.Failure(Error.Conflict("Mesaj artık gönderilemez."));
        Delivery sent;
        try { sent = await sender.Send(row.Channel, row.To, row.Template, sender.Open(row.Payload!), ct); }
        catch (CryptographicException) { sent = new(false, Error: "Kuyruk anahtarı geçersiz."); }
        metrics.RecordMessage(sent.Accepted);
        return await db.ExecuteInTransactionAsync(async token =>
        {
            row.Error = sent.Error;
            if (sent.Accepted)
            {
                row.Status = "Accepted";
                row.SentAt = now;
                row.ProviderId = sent.ProviderId;
                row.Payload = null;
                if (decimal.TryParse(config["Messaging:UnitCost:" + row.Channel], System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture, out var cost) && cost >= 0) row.Cost = cost;
            }
            else if (sent.Retry && row.Attempts < 3 && row.Template != "Test")
            {
                row.Status = "Retry";
                row.DueAt = now.AddMinutes(5 * row.Attempts);
            }
            else
            {
                row.Status = sent.Uncertain ? "Unknown" : "Failed";
                row.Payload = null;
                if (!sent.Uncertain) await Release(row, token);
            }
            await db.SaveChangesAsync(token);
            return sent.Accepted || row.Status == "Retry" ? Result<object>.Success(row.Id)
                : Result<object>.Failure(Error.BusinessRule("Mesaj gönderilemedi."));
        }, IsolationLevel.Serializable, ct);
    }

    internal async Task<bool> Notify(Business b, User recipient, string template, string body, DateTime until, bool marketing, CancellationToken ct)
    {
        var accepted = false;
        var purpose = marketing ? EnumConsentPurpose.Marketing : EnumConsentPurpose.Transactional;
        if (!marketing || ((await db.Repository<CustomerCommunicationPreference>().FindAsync(x => x.BusinessId == b.Id &&
            x.CustomerId == recipient.Id && x.Channel == EnumConsentChannel.Push && x.Purpose == purpose && x.IsAllowed && !x.IsDeleted, ct)).Any()
            && !(await db.Repository<CommunicationSuppression>().FindAsync(x => x.BusinessId == b.Id &&
            x.CustomerId == recipient.Id && x.Channel == EnumConsentChannel.Push && !x.IsDeleted, ct)).Any()))
        {
            foreach (var device in await db.Repository<DeviceToken>().FindAsync(d => d.UserId == recipient.Id && d.IsActive && !d.IsDeleted, ct))
                accepted |= await push.EnqueueAsync(new Common.Models.PushMessage { UserId = recipient.Id, Token = device.Token, Title = b.Name, Body = body }, ct);
        }
        if (b.FreeChannelsFirst && accepted) return true;
        foreach (var channel in new[] { "Sms", "WhatsApp" })
        {
            if (!(channel == "Sms" ? b.SmsEnabled : b.WhatsAppEnabled) || !await features.IsEnabledAsync(b.Id, Code(channel), ct)) continue;
            accepted |= (await Deliver(b, recipient, null, channel, template, body, ct, marketing, false, until)).IsSuccess;
            if (accepted && b.FreeChannelsFirst) break;
        }
        return accepted;
    }

    public Task<bool> Receipt(string channel, string providerId, string status, CancellationToken ct) =>
        db.ExecuteInTransactionAsync(async token =>
        {
            if (channel is not ("Sms" or "WhatsApp") || status is not ("Delivered" or "Failed" or "STOP") ||
                string.IsNullOrWhiteSpace(providerId)) return false;
            var matches = await db.Repository<MessageLog>().FindAsync(x => x.Channel == channel && x.ProviderId == providerId, token);
            if (matches.Count != 1) return false;
            var row = matches.Single();
            if (status == "STOP")
            {
                var key = PhoneKey(row.To);
                var stops = db.Repository<PhoneOptOut>();
                if (!(await stops.FindAsync(x => x.BusinessId == row.BusinessId && x.Channel == channel && x.PhoneHash == key, token)).Any())
                    await stops.AddAsync(new PhoneOptOut { BusinessId = row.BusinessId, Channel = channel, PhoneHash = key }, token);
            }
            else if (row.Status == "Accepted")
            {
                row.Status = status;
                if (status == "Delivered") row.DeliveredAt = clock.UtcNow;
                else await Release(row, token);
            }
            await db.SaveChangesAsync(token);
            return true;
        }, IsolationLevel.Serializable, ct);
}
