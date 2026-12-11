using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Commands.UpdateSubscriptionPlanPrice
{
    /// <summary>Mevcut fiyat satırını günceller; geçmiş dönem kayıtları korunur.</summary>
    public class UpdateSubscriptionPlanPriceCommand : IRequest<Result<Guid>>
    {
        public Guid PriceId { get; set; }
        public decimal? NetAmount { get; set; }
        public decimal? GrossAmount { get; set; }
        public decimal VatRate { get; set; } = 20m;
        public DateTime ValidFrom { get; set; }
        public DateTime? ValidTo { get; set; }
        public string? Reason { get; set; }
    }

    public class UpdateSubscriptionPlanPriceCommandHandler
        : IRequestHandler<UpdateSubscriptionPlanPriceCommand, Result<Guid>>
    {
        private readonly IRepository<SubscriptionPlanPrice> _priceRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public UpdateSubscriptionPlanPriceCommandHandler(
            IRepository<SubscriptionPlanPrice> priceRepository,
            ISubscriptionPricingService pricing,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _priceRepository = priceRepository;
            _pricing = pricing;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<Guid>> Handle(
            UpdateSubscriptionPlanPriceCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var price = await _priceRepository.GetByIdAsync(request.PriceId, cancellationToken);

                if (price is null)
                    return Result<Guid>.Failure(Error.NotFound("Fiyat", request.PriceId.ToString()));

                if (request.NetAmount is null && request.GrossAmount is null)
                    return Result<Guid>.Failure(Error.Validation("KDV hariç veya KDV dahil tutar girilmelidir."));

                var validFrom = request.ValidFrom == default ? price.ValidFrom : request.ValidFrom;

                await _pricing.EnsureNoOverlapAsync(
                    price.PlanId,
                    price.BillingPeriod,
                    validFrom,
                    request.ValidTo,
                    excludePriceId: price.Id,
                    cancellationToken);

                var oldValues = $"Net={price.NetAmount}; Vat={price.VatRate}; Gross={price.GrossAmount}; From={price.ValidFrom:O}; To={price.ValidTo:O}";

                if (request.NetAmount.HasValue)
                    price.SetAmounts(request.NetAmount.Value, request.VatRate);
                else
                    price.SetAmountsFromGross(request.GrossAmount!.Value, request.VatRate);

                price.SetValidity(validFrom, request.ValidTo);

                await _priceRepository.UpdateAsync(price, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink,
                    _auditContext,
                    _currentUser.UserId,
                    null,
                    "SubscriptionPlanPrice",
                    price.Id.ToString(),
                    "Update",
                    oldValues,
                    $"Net={price.NetAmount}; Vat={price.VatRate}; Gross={price.GrossAmount}; From={price.ValidFrom:O}; To={price.ValidTo:O}",
                    request.Reason,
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
                return Result<Guid>.Failure(Error.Internal("Fiyat güncellenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
