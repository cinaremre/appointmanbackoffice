using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public record PriceInput(Guid? ServiceId, Guid? EmployeeId, DayOfWeek? DayOfWeek, TimeOnly? TimeFrom, TimeOnly? TimeTo,
    int LeadTimeMin, int? LeadTimeMax, string DiscountType, decimal DiscountValue, int? MaxUses, DateTime? ValidFrom,
    DateTime? ValidTo, bool IsActive, int Priority);
public record PricingRules(Guid BusinessId, Guid? Id = null, PriceInput? Input = null) : IRequest<Result<object>>;
public record Quote(Guid BusinessId, Guid ServiceId, Guid EmployeeId, DateTime Date) : IRequest<Result<object>>;

public sealed class PricingHandler(CapacityScope scope, IUnitOfWork db, BookingCapacity booking)
    : IRequestHandler<PricingRules, Result<object>>, IRequestHandler<Quote, Result<object>>
{
    public async Task<Result<object>> Handle(Quote q, CancellationToken ct)
    {
        var business = await db.Repository<Business>().GetByIdAsync(q.BusinessId, ct);
        if (business is not { IsActive: true, IsApproved: true, IsDeleted: false } ||
            !await scope.ValidTargets(q.BusinessId, q.ServiceId, q.EmployeeId, ct))
            return Result<object>.Failure(Error.NotFoundById("Hizmet", q.ServiceId));
        var service = (await db.Repository<Service>().GetByIdAsync(q.ServiceId, ct))!;
        var rule = await booking.RuleAsync(q.BusinessId, q.ServiceId, q.EmployeeId, q.Date, ct);
        var discount = service.PriceAmount is decimal price ? rule?.Discount(price) ?? 0m : (decimal?)null;
        return Result<object>.Success(new
        {
            ServicePrice = service.PriceAmount,
            DiscountAmount = discount,
            FinalPrice = service.PriceAmount - discount,
            Currency = service.PriceCurrency,
            business.AppointmentPolicy
        });
    }

    public async Task<Result<object>> Handle(PricingRules q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, FeatureCodes.DynamicPricing, ct, q.Id != null || q.Input != null);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var repo = db.Repository<PriceRule>();
        if (q.Id == null && q.Input == null)
            return Result<object>.Success((await repo.FindAsync(x => x.BusinessId == q.BusinessId && !x.IsDeleted, ct)).OrderByDescending(x => x.Priority));
        PriceRule? old = null;
        if (q.Id is Guid id)
        {
            old = await repo.GetByIdAsync(id, ct);
            if (old == null || old.IsDeleted || old.BusinessId != q.BusinessId) return Result<object>.Failure(Error.Forbidden());
        }
        var key = q.Id;
        if (q.Input is { } p)
        {
            var rule = new PriceRule
            {
                BusinessId = q.BusinessId,
                ServiceId = p.ServiceId,
                EmployeeId = p.EmployeeId,
                DayOfWeek = p.DayOfWeek,
                TimeFrom = p.TimeFrom,
                TimeTo = p.TimeTo,
                LeadTimeMin = p.LeadTimeMin,
                LeadTimeMax = p.LeadTimeMax,
                DiscountType = p.DiscountType,
                DiscountValue = p.DiscountValue,
                MaxUses = p.MaxUses,
                ValidFrom = p.ValidFrom,
                ValidTo = p.ValidTo,
                IsActive = p.IsActive,
                Priority = p.Priority
            };
            if (!rule.Valid) return Result<object>.Failure(Error.Validation("İndirim veya geçerlilik aralığı geçersiz."));
            if (!await scope.ValidTargets(q.BusinessId, p.ServiceId, p.EmployeeId, ct)) return Result<object>.Failure(Error.Forbidden());
            // Eski randevuların işaret ettiği kural sürümünü koru.
            await repo.AddAsync(rule, ct);
            key = rule.Id;
        }
        old?.SoftDelete();
        await db.SaveChangesAsync(ct);
        return Result<object>.Success(new { Id = key });
    }
}
