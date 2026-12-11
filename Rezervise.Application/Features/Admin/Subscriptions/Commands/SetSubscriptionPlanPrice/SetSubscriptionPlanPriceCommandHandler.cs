using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Commands.SetSubscriptionPlanPrice
{
    /// <summary>
    /// Plana yeni fiyat satırı ekler. KDV hariç veya KDV dahil tutar
    /// girilebilir; diğeri servis tarafından hesaplanır. Aynı plan/dönem
    /// için tarih çakışması engellenir.
    /// </summary>
    public class SetSubscriptionPlanPriceCommand : IRequest<Result<Guid>>
    {
        public Guid PlanId { get; set; }
        public EnumBillingPeriod BillingPeriod { get; set; }
        public decimal? NetAmount { get; set; }
        public decimal? GrossAmount { get; set; }
        public decimal VatRate { get; set; } = 20m;
        public DateTime ValidFrom { get; set; }
        public DateTime? ValidTo { get; set; }
        public string? Reason { get; set; }
    }

    public class SetSubscriptionPlanPriceCommandHandler
        : IRequestHandler<SetSubscriptionPlanPriceCommand, Result<Guid>>
    {
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<SubscriptionPlanPrice> _priceRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;
        private readonly IDateTimeService _dateTime;

        public SetSubscriptionPlanPriceCommandHandler(
            IRepository<SubscriptionPlan> planRepository,
            IRepository<SubscriptionPlanPrice> priceRepository,
            ISubscriptionPricingService pricing,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext,
            IDateTimeService dateTime)
        {
            _planRepository = planRepository;
            _priceRepository = priceRepository;
            _pricing = pricing;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
            _dateTime = dateTime;
        }

        public async Task<Result<Guid>> Handle(
            SetSubscriptionPlanPriceCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var plan = await _planRepository.GetByIdAsync(request.PlanId, cancellationToken);

                if (plan is null)
                    return Result<Guid>.Failure(Error.NotFound("Plan", request.PlanId.ToString()));

                if (request.NetAmount is null && request.GrossAmount is null)
                    return Result<Guid>.Failure(Error.Validation("KDV hariç veya KDV dahil tutar girilmelidir."));

                var validFrom = request.ValidFrom == default ? _dateTime.UtcNow : request.ValidFrom;

                await _pricing.EnsureNoOverlapAsync(
                    request.PlanId,
                    request.BillingPeriod,
                    validFrom,
                    request.ValidTo,
                    excludePriceId: null,
                    cancellationToken);

                // Tek kaynak: tutar seçimine göre servis hesabı.
                var breakdown = request.NetAmount.HasValue
                    ? _pricing.CalculateFromNet(request.NetAmount.Value, request.VatRate, plan.Currency)
                    : _pricing.CalculateFromGross(request.GrossAmount!.Value, request.VatRate, plan.Currency);

                var price = new SubscriptionPlanPrice(
                    request.PlanId,
                    request.BillingPeriod,
                    breakdown.NetAmount,
                    request.VatRate,
                    validFrom,
                    request.ValidTo,
                    breakdown.Currency);

                if (!request.NetAmount.HasValue && request.GrossAmount.HasValue)
                    price.SetAmountsFromGross(request.GrossAmount.Value, request.VatRate);

                await _priceRepository.AddAsync(price, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink,
                    _auditContext,
                    _currentUser.UserId,
                    null,
                    "SubscriptionPlanPrice",
                    price.Id.ToString(),
                    "Create",
                    oldValues: null,
                    newValues: $"Plan={plan.Name}; Period={price.BillingPeriod}; Net={price.NetAmount}; Vat={price.VatRate}; Gross={price.GrossAmount}; From={price.ValidFrom:O}; To={price.ValidTo:O}",
                    reason: request.Reason,
                    cancellationToken);

                return Result<Guid>.Success(price.Id);
            }
            catch (DomainException ex) when (ex.Message.StartsWith(
                SubscriptionErrors.PricePeriodOverlap, StringComparison.Ordinal))
            {
                return Result<Guid>.Failure(SubscriptionErrors.PriceOverlap(ex.Message));
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Fiyat tanımlanırken bir hata oluştu.", ex.Message));
            }
        }
    }
}
