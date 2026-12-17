using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public record AppointmentPolicyInput(string? Text, int? NoShowThreshold, bool AutoBlacklist, bool DraftSaleOnCompletion);
public record PolicyRequest(Guid BusinessId, AppointmentPolicyInput? Input = null) : IRequest<Result<object>>;
public record ReliabilityRequest(Guid BusinessId, Guid? UserId, string? Phone) : IRequest<Result<object>>;
public record ReplyRequest(Guid ReviewId, string Action, string? Text) : IRequest<Result<object>>;
public record ReviewBlacklist(Guid BusinessId, Guid? Entry = null, string? Reason = null) : IRequest<Result<object>>;
public record DraftSale(Guid BusinessId, Guid AppointmentId) : IRequest<Result<object>>;

public record Reliability(int Score, int Completed, int NoShows, int LateCancellations, int Confirmed, int Total)
{
    public static Reliability Calculate(IEnumerable<Appointment> history, bool guest)
    {
        var rows = history.ToList();
        var missed = rows.Count(a => a.Status == EnumAppointmentStatus.NoShow);
        var completed = rows.Count(a => a.Status == EnumAppointmentStatus.Completed);
        var confirmed = rows.Count(a => a.ConfirmedAt != null || a.Status is EnumAppointmentStatus.Confirmed or EnumAppointmentStatus.Completed);
        var late = rows.Count(a => a.Status == EnumAppointmentStatus.Cancelled && a.CancelledAt > a.AppointmentDate.AddHours(-24));
        var score = 75 - (guest ? 10 : 0) + Math.Min(15, completed * 3) - missed * 20 - late * 10 + confirmed * 10 / Math.Max(1, rows.Count);
        return new Reliability(Math.Clamp(score, 0, 100), completed, missed, late, confirmed, rows.Count);
    }
}

public sealed class CustomerOperations(CapacityScope scope, IUnitOfWork db, IDateTimeService clock, IFeatureAccessService features)
    : IRequestHandler<ReviewBlacklist, Result<object>>, IRequestHandler<PolicyRequest, Result<object>>, IRequestHandler<ReliabilityRequest, Result<object>>,
      IRequestHandler<ReplyRequest, Result<object>>, IRequestHandler<DraftSale, Result<object>>
{
    public async Task<Result<object>> Handle(ReviewBlacklist q, CancellationToken ct)
    {
        var check = await scope.Check(q.BusinessId, null, ct, true);
        if (check.IsFailure) return Result<object>.Failure(check.Error!);
        var repo = db.Repository<BlacklistEntry>();
        var rows = await repo.FindAsync(x => x.BusinessId == q.BusinessId && !x.IsDeleted && x.RemovedAt == null, ct);
        if (!q.Entry.HasValue) return Result<object>.Success(rows.Select(x => new { x.Id, x.UserId, x.Reason, x.BlacklistedAt, x.AppointmentCount }));
        var entry = rows.SingleOrDefault(x => x.Id == q.Entry);
        if (entry == null) return Result<object>.Failure(Error.Forbidden());
        if (string.IsNullOrWhiteSpace(q.Reason) || q.Reason.Length > 250) return Result<object>.Failure(Error.Validation("Gerekçe yazın."));
        entry.Remove(scope.Actor.ToString(), q.Reason);
        await db.SaveChangesAsync(ct);
        return Result<object>.Success(entry.Id);
    }

    public async Task<Result<object>> Handle(PolicyRequest q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, null, ct, q.Input != null);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var b = access.Value!;
        if (q.Input is { } p)
        {
            if (p.Text?.Length > 1000 || p.NoShowThreshold is < 1 or > 100 || p.AutoBlacklist && !p.NoShowThreshold.HasValue)
                return Result<object>.Failure(Error.Validation("Politika metnini ve gelmeme eşiğini kontrol edin."));
            if (p.DraftSaleOnCompletion && !await features.IsEnabledAsync(b.Id, FeatureCodes.CashManagement, ct))
                return Result<object>.Failure(FeatureErrors.NotEnabled());
            b.AppointmentPolicy = p.Text?.Trim();
            b.NoShowThreshold = p.NoShowThreshold;
            b.AutoBlacklist = p.AutoBlacklist;
            b.DraftSaleOnCompletion = p.DraftSaleOnCompletion;
            await db.SaveChangesAsync(ct);
        }
        return Result<object>.Success(new { Text = b.AppointmentPolicy, b.NoShowThreshold, b.AutoBlacklist, b.DraftSaleOnCompletion });
    }

    public async Task<Result<object>> Handle(ReliabilityRequest q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, null, ct);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var phone = q.Phone?.Trim();
        if (!q.UserId.HasValue)
        {
            if (string.IsNullOrWhiteSpace(phone)) return Result<object>.Failure(Error.Validation("Telefon gereklidir."));
            try { phone = new Domain.ValueObjects.PhoneNumber(phone).Value; }
            catch (Exception ex) when (ex is ArgumentException or Domain.Exceptions.DomainException)
            { return Result<object>.Failure(Error.Validation("Telefon geçersiz.")); }
        }
        var history = await db.Repository<Appointment>().FindAsync(a => !a.IsDeleted && a.BusinessId == q.BusinessId &&
            (q.UserId.HasValue ? a.UserId == q.UserId : a.UserId == null && a.GuestPhoneNumber == phone), ct);
        var score = Reliability.Calculate(history, !q.UserId.HasValue);
        return Result<object>.Success(new { Reliability = score, ThresholdReached = score.NoShows >= access.Value!.NoShowThreshold, access.Value.AppointmentPolicy });
    }

    public async Task<Result<object>> Handle(ReplyRequest q, CancellationToken ct)
    {
        var review = await db.Repository<Review>().GetByIdAsync(q.ReviewId, ct);
        if (review == null || review.IsDeleted || !review.IsVisible) return Result<object>.Failure(Error.NotFoundById("Yorum", q.ReviewId));
        if (q.Action != "read")
        {
            var access = await scope.Check(review.BusinessId, FeatureCodes.ReviewReply, ct, true);
            if (access.IsFailure) return Result<object>.Failure(access.Error!);
        }
        else if (!await features.IsEnabledAsync(review.BusinessId, FeatureCodes.ReviewReply, ct))
            return Result<object>.Success(new { Text = (string?)null });
        var repo = db.Repository<ReviewReply>();
        var reply = (await repo.FindAsync(x => x.BusinessId == review.BusinessId && x.ReviewId == q.ReviewId && !x.IsDeleted, ct)).SingleOrDefault();
        if (q.Action == "read") return Result<object>.Success(new { Text = reply?.Text, CreatedAt = reply?.CreatedAt, UpdatedAt = reply?.UpdatedAt });
        if (q.Action == "create" && reply != null) return Result<object>.Failure(Error.Conflict("Yorum zaten yanıtlanmış."));
        if (q.Action != "create" && reply == null) return Result<object>.Failure(Error.NotFoundById("Yanıt", q.ReviewId));
        if (q.Action == "delete") reply!.SoftDelete();
        else
        {
            if (string.IsNullOrWhiteSpace(q.Text) || q.Text.Length > 2000) return Result<object>.Failure(Error.Validation("Yanıt 1–2000 karakter olmalıdır."));
            if (reply == null)
            {
                reply = new ReviewReply { BusinessId = review.BusinessId, ReviewId = review.Id, CreatedBy = scope.Actor };
                await repo.AddAsync(reply, ct);
            }
            reply.Text = q.Text.Trim();
        }
        await db.SaveChangesAsync(ct);
        return Result<object>.Success(reply!.Id);
    }

    public async Task<Result<object>> Handle(DraftSale q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, FeatureCodes.CashManagement, ct, true);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        return await db.ExecuteInTransactionAsync(async token =>
        {
            var a = await db.Repository<Appointment>().GetByIdAsync(q.AppointmentId, token);
            if (a == null || a.IsDeleted || a.BusinessId != q.BusinessId) return Result<object>.Failure(Error.Forbidden());
            return await CreateDraft(db, a, clock.UtcNow, token);
        }, System.Data.IsolationLevel.Serializable, ct);
    }

    public static async Task<Result<object>> CreateDraft(IUnitOfWork db, Appointment a, DateTime now, CancellationToken ct)
    {
        if (a.Status != EnumAppointmentStatus.Completed || a.ServicePrice == null || a.Currency == null)
            return Result<object>.Failure(Error.Validation("Fiyatı kayıtlı, tamamlanmış bir randevu gereklidir."));
        var sales = db.Repository<Sale>();
        if ((await sales.FindAsync(s => s.BusinessId == a.BusinessId && s.AppointmentId == a.Id && !s.IsDeleted && s.Status != EnumSaleStatus.Cancelled, ct)).Count > 0)
            return Result<object>.Failure(Error.Conflict("Randevu zaten satışa bağlı."));
        var sale = new Sale(a.BusinessId, now, a.Currency, a.Id, a.UserId);
        sale.AddLine(new SaleLine(sale.Id, EnumSaleItemType.Service, a.ServiceId, null, a.GroupSize, a.ServicePrice.Value, a.DiscountAmount ?? 0, 0, a.EmployeeId));
        await sales.AddAsync(sale, ct);
        return Result<object>.Success(sale.Id);
    }
}
