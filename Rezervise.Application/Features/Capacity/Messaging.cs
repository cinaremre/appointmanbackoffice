using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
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

public record Delivery(bool Accepted, string? ProviderId = null, string? Error = null, bool Retry = false, bool Uncertain = false);
public interface IMessageSender
{
    string Seal(string message);
    string Open(string message);
    bool Enabled(string channel);
    Task<Delivery> Send(string channel, string phone, string template, string text, CancellationToken ct);
}

public record MessageSettings(bool SmsEnabled, bool WhatsAppEnabled, bool AutoCancelUnconfirmed, bool FreeChannelsFirst = false, decimal? SmsSpendLimit = null, decimal? WhatsAppSpendLimit = null);
public record TemplateInput(string Channel, string Name, string Text);
public record MessagingRequest(Guid BusinessId, string Section, MessageSettings? Settings = null, TemplateInput? Template = null, string? Channel = null) : IRequest<Result<object>>;
public record RespondToAppointment(Guid? Id, string Token, bool Confirm) : IRequest<Result<object>>;

public sealed partial class Messaging(IUnitOfWork db, IFeatureAccessService features, IDateTimeService clock, IMessageSender sender,
    CapacityScope scope, IEmailQueue email, IPushQueue push, IConfiguration config, Common.Diagnostics.RezerviseMetrics metrics)
    : IRequestHandler<MessagingRequest, Result<object>>, IRequestHandler<RespondToAppointment, Result<object>>
{
    public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>
    {
        ["ConfirmationRequest"] = "{ad}, {işletme} randevunuzu teyit edin. {hizmet} · {tarih} · {personel}",
        ["Waitlist"] = "{işletme} için {tarih} saatinde boşluk açıldı. Teklifi uygulamadan yanıtlayabilirsiniz.",
        ["Rebook"] = "{işletme} için yeni randevu öneriniz hazır.",
        ["Reminder"] = "{ad}, {işletme} randevunuzu hatırlatırız. {tarih}",
        ["Confirmed"] = "Randevunuz onaylandı. {tarih}",
        ["Cancelled"] = "Randevunuz iptal edildi. {tarih}",
        ["Rescheduled"] = "Yeni randevu tarihiniz {tarih}",
        ["NoShowFollowUp"] = "Yeni randevu için {işletme} ile iletişime geçebilirsiniz.",
        ["ReviewRequest"] = "Deneyiminizi {işletme} ile paylaşın."
    };
    public static string Digest(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    private static string Code(string channel) => channel == "Sms" ? FeatureCodes.SmsReminder : FeatureCodes.WhatsAppReminder;

    public async Task<Result<object>> Handle(RespondToAppointment q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q.Token) || q.Token.Length != 64) return Result<object>.Failure(Error.Validation("Geçersiz bağlantı."));
        return await db.ExecuteInTransactionAsync(async token =>
        {
            var hash = Digest(q.Token);
            var record = (await db.Repository<ConfirmationToken>().FindAsync(x => x.Hash == hash && !x.IsDeleted, token)).SingleOrDefault();
            if (record == null || (q.Id.HasValue && record.AppointmentId != q.Id)) return Result<object>.Failure(Error.Forbidden());
            var a = await db.Repository<Appointment>().GetByIdAsync(record.AppointmentId, token);
            var now = clock.UtcNow;
            if (a == null || a.IsDeleted || a.Status != EnumAppointmentStatus.Pending || a.AppointmentDate <= now || !record.Redeem(now))
                return Result<object>.Failure(Error.Conflict("Bağlantı artık geçerli değil."));
            if (q.Confirm) a.Confirm("Müşteri", now);
            else a.Cancel("Müşteri reddetti", "Müşteri", now);
            return Result<object>.Success(new { a.Status });
        }, System.Data.IsolationLevel.Serializable, ct);
    }

    public async Task<Result<object>> Handle(MessagingRequest q, CancellationToken ct)
    {
        var access = q.Section == "stop" && scope.Actor != Guid.Empty && await db.Repository<Business>().GetByIdAsync(q.BusinessId, ct) is { IsDeleted: false } business
            ? Result<Business>.Success(business) : await scope.Check(q.BusinessId, null, ct, true);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var b = access.Value!;
        if (q.Settings is { } settings)
        {
            if ((settings.SmsEnabled && !await features.IsEnabledAsync(b.Id, FeatureCodes.SmsReminder, ct)) ||
                (settings.WhatsAppEnabled && !await features.IsEnabledAsync(b.Id, FeatureCodes.WhatsAppReminder, ct)))
                return Result<object>.Failure(FeatureErrors.NotEnabled());
            if (settings.SmsSpendLimit is < 0 or > 10000000 || settings.WhatsAppSpendLimit is < 0 or > 10000000)
                return Result<object>.Failure(Error.Validation("Harcama limiti geçersiz."));
            b.SmsSpendLimit = settings.SmsSpendLimit;
            b.WhatsAppSpendLimit = settings.WhatsAppSpendLimit;
            b.SmsEnabled = settings.SmsEnabled; b.WhatsAppEnabled = settings.WhatsAppEnabled;
            b.AutoCancelUnconfirmed = settings.AutoCancelUnconfirmed; b.FreeChannelsFirst = settings.FreeChannelsFirst;
            await db.SaveChangesAsync(ct);
        }
        if (q.Section == "settings") return Result<object>.Success(new MessageSettings(b.SmsEnabled, b.WhatsAppEnabled, b.AutoCancelUnconfirmed, b.FreeChannelsFirst, b.SmsSpendLimit, b.WhatsAppSpendLimit));
        if (q.Section == "logs")
            return Result<object>.Success((await db.Repository<MessageLog>().FindAsync(x => x.BusinessId == b.Id && !x.IsDeleted, ct))
                .OrderByDescending(x => x.CreatedAt).Take(100).Select(x => new { x.Channel, x.Id, x.Template, x.Status, x.SentAt, x.DeliveredAt, x.Cost, x.Attempts, x.Error, x.CreatedAt }));
        var templates = db.Repository<MessageTemplate>();
        if (q.Section == "templates" && q.Template == null)
            return Result<object>.Success(new { Defaults, Items = await templates.FindAsync(x => x.BusinessId == b.Id && !x.IsDeleted, ct) });
        var channel = q.Template?.Channel ?? q.Channel;
        if (channel is not ("Sms" or "WhatsApp")) return Result<object>.Failure(Error.Validation("Geçersiz kanal."));
        if (q.Section == "stop")
        {
            var suppressions = db.Repository<CommunicationSuppression>();
            var selected = Enum.Parse<EnumConsentChannel>(channel);
            if (!(await suppressions.FindAsync(x => x.BusinessId == b.Id && x.CustomerId == scope.Actor && x.Channel == selected && !x.IsDeleted, ct)).Any())
                await suppressions.AddAsync(new CommunicationSuppression(b.Id, scope.Actor, selected, "STOP"), ct);
            await db.SaveChangesAsync(ct);
            return Result<object>.Success(true);
        }
        if (!await features.IsEnabledAsync(b.Id, Code(channel), ct)) return Result<object>.Failure(FeatureErrors.NotEnabled());
        if (q.Template is { } p)
        {
            if (string.IsNullOrWhiteSpace(p.Name) || !Defaults.ContainsKey(p.Name) || string.IsNullOrWhiteSpace(p.Text) || p.Text.Length > 500)
                return Result<object>.Failure(Error.Validation("Şablon adı veya içerik geçersiz."));
            var item = (await templates.FindAsync(x => x.BusinessId == b.Id && x.Channel == channel && x.Name == p.Name && !x.IsDeleted, ct)).SingleOrDefault();
            if (item == null) { item = new MessageTemplate { BusinessId = b.Id, Channel = channel, Name = p.Name }; await templates.AddAsync(item, ct); }
            item.Text = p.Text;
            await db.SaveChangesAsync(ct);
            return Result<object>.Success(item.Id);
        }
        var owner = await db.Repository<User>().GetByIdAsync(scope.Actor, ct);
        return await Deliver(b, owner, null, channel, "Test", "Test mesajı", ct);
    }

    internal async Task<Result<object>> Deliver(Business b, User? user, Appointment? a, string channel, string template, string text, CancellationToken ct, bool marketing = false, bool queued = false, DateTime? validUntil = null)
    {
        var phone = user?.PhoneNumber?.Value ?? a?.GuestPhoneNumber;
        if (!sender.Enabled(channel) || string.IsNullOrWhiteSpace(phone))
            return Result<object>.Failure(Error.Validation("Sağlayıcı veya telefon yapılandırılmamış."));
        var log = new MessageLog { ValidUntil = validUntil, SlotDate = a?.AppointmentDate, Payload = sender.Seal(text), RecipientId = user?.Id, Marketing = marketing, DueAt = clock.UtcNow, UsagePeriod = clock.UtcNow.ToString("yyyy-MM"), BusinessId = b.Id, AppointmentId = a?.Id, Channel = channel, Template = template, To = phone, Status = "Queued", ConsentSource = user == null ? "GuestBusiness" : "Transactional" };
        var reservation = await db.ExecuteInTransactionAsync(async token =>
        {
            if (await Blocked(log, token)) return Result.Failure(Error.Forbidden());
            if (user == null && (marketing || a == null || a.UserId != null)) return Result.Failure(Error.Forbidden());
            var logs = db.Repository<MessageLog>();
            var since = clock.UtcNow.AddHours(-1);
            if (template == "Test" && (await logs.FindAsync(x => x.BusinessId == b.Id && x.Template == "Test" && x.CreatedAt >= since, token)).Count >= 3)
                return Result.Failure(Error.TooManyRequests("Saatte en fazla üç test gönderilebilir.", 3600));
            var budget = channel == "Sms" ? b.SmsSpendLimit : b.WhatsAppSpendLimit;
            var costConfigured = decimal.TryParse(config["Messaging:UnitCost:" + channel], System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var cost) && cost > 0;
            if (budget.HasValue)
            {
                if (!costConfigured) return Result.Failure(Error.Conflict("Limit için kanal birim maliyeti gerekli."));
                var period = log.UsagePeriod;
                var spent = (await logs.FindAsync(x => x.BusinessId == b.Id && x.Channel == channel && x.UsagePeriod == period && !x.Released, token)).Sum(x => x.Cost);
                if (spent + cost > budget.Value) return Result.Failure(FeatureErrors.QuotaExceeded("Aylık kanal harcama limiti aşıldı."));
            }
            log.Cost = costConfigured ? cost : 0;
            log.TrialId = (await features.GetAsync(b.Id, Code(channel), token)).TrialId;
            var result = await features.EnsureAndConsumeAsync(b.Id, Code(channel), 1, token);
            if (result.IsSuccess) await logs.AddAsync(log, token);
            return result;
        }, System.Data.IsolationLevel.Serializable, ct);
        if (reservation.IsFailure) return Result<object>.Failure(reservation.Error!);
        if (queued) return Result<object>.Success(log.Id);
        return await Dispatch(log, ct);
    }

    public async Task Sweep(CancellationToken ct)
    {
        var now = clock.UtcNow;
        await Drain(ct);
        var upper = now.AddHours(48);
        var rows = await db.Repository<Appointment>().FindAsync(a => !a.IsDeleted && a.AppointmentDate > now &&
            (a.Status == EnumAppointmentStatus.Pending || a.Status == EnumAppointmentStatus.Confirmed && a.AppointmentDate <= upper), ct);
        foreach (var a in rows)
        {
            var b = await db.Repository<Business>().GetByIdAsync(a.BusinessId, ct);
            if (b is not { IsActive: true, IsDeleted: false }) continue;
            var logs = await db.Repository<MessageLog>().FindAsync(x => x.AppointmentId == a.Id && (x.SlotDate == null || x.SlotDate == a.AppointmentDate) && !x.IsDeleted, ct);
            var pending = a.Status == EnumAppointmentStatus.Pending;
            var reminder = a.AppointmentDate <= now.AddHours(24);
            var sent = logs.FirstOrDefault(x => x.Template == "ConfirmationRequest" && x.Status is "Sent" or "Accepted" or "Delivered");
            if (pending && b.AutoCancelUnconfirmed && logs.Any(x => x.Template == "ConfirmationRequest" && x.DeliveredAt <= now.AddHours(-24)) && reminder)
            {
                a.Cancel("Teyit süresi doldu", "System", now);
                await db.SaveChangesAsync(ct);
                continue;
            }
            var name = pending && sent == null ? "ConfirmationRequest" : "Reminder";
            if ((!pending || a.UserId == null) && !(b.SmsEnabled && await features.IsEnabledAsync(b.Id, FeatureCodes.SmsReminder, ct))
                && !(b.WhatsAppEnabled && await features.IsEnabledAsync(b.Id, FeatureCodes.WhatsAppReminder, ct))) continue;
            if (name == "Reminder" && !reminder || logs.Any(x => x.Template == name && x.Channel == "Workflow")) continue;
            var user = a.UserId is Guid uid ? await db.Repository<User>().GetByIdAsync(uid, ct) : null;
            var service = await db.Repository<Service>().GetByIdAsync(a.ServiceId, ct);
            var staff = await db.Repository<Employee>().GetByIdAsync(a.EmployeeId, ct);
            var links = "";
            if (pending)
            {
                var root = config["Messaging:PublicBaseUrl"]?.TrimEnd('/');
                if (!Uri.TryCreate(root, UriKind.Absolute, out var url) || url.Scheme != "https") continue;
                var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                await db.Repository<ConfirmationToken>().AddAsync(new ConfirmationToken { AppointmentId = a.Id, Hash = Digest(secret), ExpiresAt = upper }, ct);
                links = $" Teyit {root}/confirm/{secret} İptal {root}/cancel/{secret}";
            }
            var marker = new MessageLog { BusinessId = b.Id, AppointmentId = a.Id, Channel = "Workflow", Template = name, Status = "Pending" };
            await db.Repository<MessageLog>().AddAsync(marker, ct);
            await db.SaveChangesAsync(ct);
            string Render(string value) => value.Replace("{ad}", user?.FirstName ?? a.GuestFirstName).Replace("{işletme}", b.Name)
                .Replace("{hizmet}", service?.Name).Replace("{personel}", staff?.FirstName)
                .Replace("{tarih}", clock.ToBusinessLocalTime(a.AppointmentDate).ToString("dd.MM.yyyy HH:mm")) + links;
            var body = Render(Defaults[name]);
            var delivered = false;
            if (pending && user != null)
            {
                if (!string.IsNullOrWhiteSpace(user.Email)) delivered = email.TryEnqueue(new EmailMessage
                {
                    To = user.Email,
                    Subject = "Randevu teyidi",
                    TextBody = body,
                    HtmlBody = System.Net.WebUtility.HtmlEncode(body)
                });
                foreach (var device in await db.Repository<DeviceToken>().FindAsync(d => d.UserId == user.Id && d.IsActive && !d.IsDeleted, ct))
                    delivered |= await push.EnqueueAsync(new PushMessage { UserId = user.Id, Token = device.Token, Title = "Randevu teyidi", Body = body }, ct);
            }
            foreach (var channel in new[] { "Sms", "WhatsApp" })
            {
                if (delivered && b.FreeChannelsFirst) break;
                if (!(channel == "Sms" ? b.SmsEnabled : b.WhatsAppEnabled) || !await features.IsEnabledAsync(b.Id, Code(channel), ct)) continue;
                var custom = (await db.Repository<MessageTemplate>().FindAsync(t => t.BusinessId == b.Id && t.Channel == channel && t.Name == name && !t.IsDeleted, ct)).FirstOrDefault();
                delivered |= (await Deliver(b, user, a, channel, name, Render(custom?.Text ?? Defaults[name]), ct)).IsSuccess;
            }
            marker.Status = delivered ? "Sent" : "Skipped";
            marker.SentAt = delivered ? now : null;
            await db.SaveChangesAsync(ct);
        }
    }
}
