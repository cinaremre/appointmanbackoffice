using Rezervise.Application.Features.Admin.Common;
using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public record ReferralInput(string Code, Guid InviterId, Guid InviteeId, string Reward);
public record Referrals(Guid BusinessId, ReferralInput? Input = null) : IRequest<Result<object>>;
public record FeaturedInput(bool IsFeatured, DateTime? FeaturedUntil, string Reason);
public record ManageBusiness(Guid BusinessId, string Action, Guid? Id = null, FeaturedInput? Input = null, string? Reason = null) : IRequest<Result<object>>;

public sealed class ReferralHandler(CapacityScope scope, IUnitOfWork db) : IRequestHandler<Referrals, Result<object>>
{
    public async Task<Result<object>> Handle(Referrals q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, null, ct, true);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var repo = db.Repository<Referral>();
        if (q.Input is not { } p) return Result<object>.Success(await repo.FindAsync(x => x.BusinessId == q.BusinessId && !x.IsDeleted, ct));
        if (p.InviterId == p.InviteeId || string.IsNullOrWhiteSpace(p.Code) || p.Code.Length > 80 || string.IsNullOrWhiteSpace(p.Reward) || p.Reward.Length > 160)
            return Result<object>.Failure(Error.Validation("Davet bilgileri geçersiz."));
        var customers = await db.Repository<Appointment>().FindAsync(x => x.BusinessId == q.BusinessId && !x.IsDeleted &&
            (x.UserId == p.InviterId || x.UserId == p.InviteeId), ct);
        if (customers.Select(x => x.UserId).Distinct().Count() != 2) return Result<object>.Failure(Error.Forbidden());
        if ((await repo.FindAsync(x => x.BusinessId == q.BusinessId && x.InviteeId == p.InviteeId && !x.IsDeleted, ct)).Any())
            return Result<object>.Failure(Error.Conflict("Müşterinin davet kaydı zaten var."));
        var referral = new Referral { BusinessId = q.BusinessId, Code = p.Code.Trim(), InviterId = p.InviterId, InviteeId = p.InviteeId, Reward = p.Reward.Trim() };
        await repo.AddAsync(referral, ct);
        await db.SaveChangesAsync(ct);
        return Result<object>.Success(referral.Id);
    }
}

public sealed class BusinessAdminHandler(IUnitOfWork db, ICurrentUserService actor, IAdminAuditSink audit, IAdminAuditContext context, IDateTimeService clock)
    : IRequestHandler<ManageBusiness, Result<object>>
{
    public async Task<Result<object>> Handle(ManageBusiness q, CancellationToken ct)
    {
        if (!actor.IsAuthenticated || actor.UserId == null || !new[] { "Admin", "SuperAdmin", "PlatformAdmin" }.Any(actor.IsInRole))
            return Result<object>.Failure(Error.Forbidden());
        var b = await db.Repository<Business>().GetByIdAsync(q.BusinessId, ct);
        if (b == null || b.IsDeleted) return Result<object>.Failure(Error.NotFoundById("İşletme", q.BusinessId));
        if (q.Action == "summary")
        {
            var referrals = await db.Repository<Referral>().FindAsync(x => x.BusinessId == b.Id && !x.IsDeleted, ct);
            var replies = await db.Repository<ReviewReply>().FindAsync(x => x.BusinessId == b.Id && !x.IsDeleted, ct);
            return Result<object>.Success(new
            {
                b.IsFeatured,
                b.FeaturedUntil,
                Referrals = referrals.GroupBy(x => x.Code).Select(g => new { Code = g.Key, Count = g.Count() }),
                Replies = replies.Select(x => new { x.Id, x.ReviewId, x.Text })
            });
        }
        var reason = q.Input?.Reason ?? q.Reason;
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500) return Result<object>.Failure(Error.Validation("Gerekçe gereklidir."));
        string type, before, after;
        if (q.Input is { } input)
        {
            if (input.IsFeatured && input.FeaturedUntil <= clock.UtcNow) return Result<object>.Failure(Error.Validation("Bitiş gelecekte olmalıdır."));
            type = "Business";
            before = $"{b.IsFeatured} {b.FeaturedUntil:O}";
            b.IsFeatured = input.IsFeatured;
            b.FeaturedUntil = input.IsFeatured ? input.FeaturedUntil : null;
            after = $"{b.IsFeatured} {b.FeaturedUntil:O}";
        }
        else if (q.Action == "revoke" && q.Id.HasValue)
        {
            var row = await db.Repository<BusinessFeatureOverride>().GetByIdAsync(q.Id.Value, ct);
            if (row == null || row.BusinessId != b.Id || row.IsDeleted) return Result<object>.Failure(Error.Forbidden());
            type = "BusinessFeatureOverride"; before = $"{row.FeatureId} {row.IsEnabled}"; after = "Kaldırıldı";
            row.SoftDelete();
        }
        else if (q.Action == "moderate" && q.Id.HasValue)
        {
            var row = await db.Repository<ReviewReply>().GetByIdAsync(q.Id.Value, ct);
            if (row == null || row.BusinessId != b.Id || row.IsDeleted) return Result<object>.Failure(Error.Forbidden());
            type = "ReviewReply"; before = row.ReviewId.ToString(); after = "Kaldırıldı";
            row.SoftDelete();
        }
        else return Result<object>.Failure(Error.Validation("İşlem geçersiz."));
        await db.SaveChangesAsync(ct);
        await AdminAuditRecorder.RecordAsync(audit, context, actor.UserId, b.Id, type, (q.Id ?? b.Id).ToString(), q.Action, before, after, reason, ct);
        return Result<object>.Success(true);
    }
}
