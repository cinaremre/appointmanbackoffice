using Microsoft.Extensions.Configuration;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Features.Appointments.Commands.CreateAppointment;
using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public record RebookingSettings(int? Weeks, bool Automatic);
public record RebookRequest(Guid BusinessId, Guid? AppointmentId = null, RebookingSettings? Settings = null) : IRequest<Result<object>>;
public record AcceptProposal(Guid Id, string? Secret = null) : IRequest<Result<object>>;

public sealed class Rebooking(CapacityScope scope, IUnitOfWork db, IFeatureAccessService features, IDateTimeService clock,
    ISender sender, IEmailQueue email, IConfiguration configuration, Messaging? messaging = null) : IRequestHandler<RebookRequest, Result<object>>, IRequestHandler<AcceptProposal, Result<object>>
{
    public async Task<Result<object>> Handle(RebookRequest q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, FeatureCodes.RecurringAppointments, ct, true);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var b = access.Value!;
        if (q.Settings is { } s)
        {
            if (s.Weeks is < 1 or > 12 || s.Automatic && !s.Weeks.HasValue)
                return Result<object>.Failure(Error.Validation("Yeniden planlama aralığı 1–12 hafta olmalıdır."));
            b.RebookWeeks = s.Weeks;
            b.AutoRebook = s.Automatic;
            await db.SaveChangesAsync(ct);
        }
        if (q.AppointmentId is Guid id)
        {
            var a = await db.Repository<Appointment>().GetByIdAsync(id, ct);
            if (a == null || a.IsDeleted || a.BusinessId != b.Id) return Result<object>.Failure(Error.Forbidden());
            var proposal = await Propose(b, a, ct);
            return proposal == null ? Result<object>.Failure(Error.Validation("Gelecek tarihli öneri için tamamlanmış, kayıtlı müşteri randevusu gereklidir.")) :
                Result<object>.Success(proposal);
        }
        return Result<object>.Success(new RebookingSettings(b.RebookWeeks, b.AutoRebook));
    }

    private async Task<RebookProposal?> Propose(Business b, Appointment a, CancellationToken ct)
    {
        if (a.Status != EnumAppointmentStatus.Completed || a.UserId is not Guid customer) return null;
        var repo = db.Repository<RebookProposal>();
        var existing = (await repo.FindAsync(x => x.BusinessId == b.Id && x.AppointmentId == a.Id && !x.IsDeleted, ct)).SingleOrDefault();
        if (existing != null) return existing;
        var next = clock.ToUtc(clock.ToBusinessLocalTime(a.AppointmentDate).AddDays(7 * (b.RebookWeeks ?? 4)));
        if (next <= clock.UtcNow) return null;
        var expiry = clock.UtcNow.AddHours(48);
        var proposal = new RebookProposal { AppointmentId = a.Id, BusinessId = b.Id, CustomerId = customer, ProposedAt = next, ExpiresAt = expiry < next ? expiry : next };
        await repo.AddAsync(proposal, ct);
        await db.SaveChangesAsync(ct);
        return proposal;
    }

    public async Task<Result<object>> Handle(AcceptProposal q, CancellationToken ct)
    {
        var id = q.Id;
        if (q.Secret != null)
        {
            if (q.Secret.Length != 64) return Result<object>.Failure(Error.Forbidden());
            var digest = Messaging.Digest("rebook:" + q.Secret);
            var token = (await db.Repository<ConfirmationToken>().FindAsync(x => x.Hash == digest && !x.IsDeleted, ct)).SingleOrDefault();
            if (token == null || token.ExpiresAt <= clock.UtcNow) return Result<object>.Failure(Error.Forbidden());
            id = token.AppointmentId;
        }
        var proposal = await db.Repository<RebookProposal>().GetByIdAsync(id, ct);
        if (proposal == null || proposal.IsDeleted || q.Secret == null && proposal.CustomerId != scope.Actor) return Result<object>.Failure(Error.Forbidden());
        if (!await features.IsEnabledAsync(proposal.BusinessId, FeatureCodes.RecurringAppointments, ct)) return Result<object>.Failure(FeatureErrors.NotEnabled());
        if (proposal.AcceptedAppointmentId.HasValue) return Result<object>.Success(proposal.AcceptedAppointmentId.Value);
        if (proposal.ExpiresAt <= clock.UtcNow) return Result<object>.Failure(Error.Conflict("Öneri süresi doldu."));
        var a = await db.Repository<Appointment>().GetByIdAsync(proposal.AppointmentId, ct);
        if (a == null || a.BusinessId != proposal.BusinessId || a.IsDeleted || a.UserId != proposal.CustomerId) return Result<object>.Failure(Error.Forbidden());
        var result = await sender.Send(Command(a, proposal), ct);
        if (result.IsFailure) return Result<object>.Failure(result.Error!);

        return Result<object>.Success(result.Value);
    }

    private static CreateAppointmentCommand Command(Appointment a, RebookProposal p) => new()
    {
        ProposalId = p.Id,
        BusinessId = p.BusinessId,
        UserId = p.CustomerId,
        ServiceId = a.ServiceId,
        EmployeeId = a.EmployeeId,
        AppointmentDate = p.ProposedAt,
        GroupSize = a.GroupSize,
        IdempotencyKey = "rebook-" + p.Id.ToString("N")
    };

    public async Task Sweep(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var businesses = await db.Repository<Business>().FindAsync(x => x.IsActive && !x.IsDeleted && x.RebookWeeks != null, ct);
        foreach (var b in businesses)
        {
            if (!await features.IsEnabledAsync(b.Id, FeatureCodes.RecurringAppointments, ct)) continue;
            var since = now.AddDays(-1);
            var recent = await db.Repository<Appointment>().FindAsync(x => !x.IsDeleted && x.UserId != null && x.BusinessId == b.Id &&
                x.Status == EnumAppointmentStatus.Completed && x.CompletedAt >= since && x.SeriesId == null, ct);
            foreach (var a in recent)
            {
                var p = await Propose(b, a, ct);
                if (p == null || p.NotifiedAt != null || p.AcceptedAppointmentId != null || p.ExpiresAt <= now) continue;
                var customer = await db.Repository<User>().GetByIdAsync(p.CustomerId, ct);
                if (customer is not { IsDeleted: false }) continue;
                var canEmail = !string.IsNullOrWhiteSpace(customer.Email) && await CanEmail(b.Id, p.CustomerId, ct);
                if ((await db.Repository<Appointment>().FindAsync(x => x.BusinessId == b.Id && x.UserId == p.CustomerId && x.ServiceId == a.ServiceId &&
                    !x.IsDeleted && x.AppointmentDate > now && (x.Status == EnumAppointmentStatus.Pending || x.Status == EnumAppointmentStatus.Confirmed), ct)).Any()) continue;
                if (canEmail && b.AutoRebook && (await db.Repository<CustomerCommunicationPreference>().FindAsync(x =>
                    x.BusinessId == b.Id && x.CustomerId == p.CustomerId && x.Channel == EnumConsentChannel.Email &&
                    x.Purpose == EnumConsentPurpose.AutomaticRebooking && x.IsAllowed && !x.IsDeleted, ct)).Any())
                {
                    var booked = await sender.Send(Command(a, p), ct);
                    if (booked.IsSuccess) continue;
                }
                var link = configuration["Messaging:PublicBaseUrl"]?.TrimEnd('/');
                if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != "https") continue;
                if (!canEmail && (messaging == null || !(await db.Repository<CustomerCommunicationPreference>().FindAsync(x =>
                    x.BusinessId == b.Id && x.CustomerId == p.CustomerId && x.Purpose == EnumConsentPurpose.Marketing &&
                    x.Channel != EnumConsentChannel.Email && x.IsAllowed && !x.IsDeleted, ct)).Any())) continue;
                var secret = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
                var token = new ConfirmationToken
                {
                    AppointmentId = p.Id,
                    Hash = Messaging.Digest("rebook:" + secret),
                    ExpiresAt = p.ExpiresAt
                };
                await db.Repository<ConfirmationToken>().AddAsync(token, ct);
                await db.SaveChangesAsync(ct);
                var text = $"{clock.ToBusinessLocalTime(p.ProposedAt):dd.MM.yyyy HH:mm} için yeni randevu öneriniz";
                var notified = canEmail && email.TryEnqueue(new EmailMessage
                {
                    To = customer.Email,
                    Subject = "Yeni randevu önerisi",
                    TextBody = text,
                    HtmlBody = $"{text} <a href=\"{System.Net.WebUtility.HtmlEncode(link)}/rebook/{secret}\">Öneriyi incele</a>"
                });
                if (messaging != null && (!notified || !b.FreeChannelsFirst))
                    notified |= await messaging.Notify(b, customer, "Rebook", $"{text} {link}/rebook/{secret}", p.ExpiresAt, true, ct);
                if (notified) p.NotifiedAt = now;
                else token.Redeem(now);
                await db.SaveChangesAsync(ct);
            }
        }
    }

    public async Task<bool> CanEmail(Guid business, Guid user, CancellationToken ct)
    {
        var allowed = await db.Repository<CustomerCommunicationPreference>().FindAsync(x => x.BusinessId == business && x.CustomerId == user &&
            x.Channel == EnumConsentChannel.Email && x.Purpose == EnumConsentPurpose.Marketing && x.IsAllowed && !x.IsDeleted, ct);
        var suppressed = await db.Repository<CommunicationSuppression>().FindAsync(x => x.BusinessId == business && x.CustomerId == user &&
            x.Channel == EnumConsentChannel.Email && !x.IsDeleted, ct);
        return allowed.Count > 0 && suppressed.Count == 0;
    }
}
