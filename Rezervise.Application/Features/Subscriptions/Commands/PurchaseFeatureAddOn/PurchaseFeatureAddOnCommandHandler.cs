using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Commands.PurchaseFeatureAddOn
{
    /// <summary>
    /// İşletmenin bir eklentiyi (add-on) satın alması. Fiyat, dönem ve KDV
    /// FeaturePrice snapshot'ından alınır; ödeme plan dönemiyle hizalanır ve
    /// tek AddOn kalemi olarak SubscriptionPayment'a yazılır.
    /// </summary>
    public class PurchaseFeatureAddOnCommand : IRequest<Result<PurchaseFeatureAddOnResultDto>>
    {
        public Guid BusinessId { get; set; }
        public string FeatureCode { get; set; } = string.Empty;
        public EnumBillingPeriod BillingPeriod { get; set; } = EnumBillingPeriod.Monthly;
        public int Quantity { get; set; } = 1;
        [System.Text.Json.Serialization.JsonIgnore]
        public string? IdempotencyKey { get; set; }
    }

    public class PurchaseFeatureAddOnCommandHandler
        : IRequestHandler<PurchaseFeatureAddOnCommand, Result<PurchaseFeatureAddOnResultDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<FeaturePrice> _featurePriceRepository;
        private readonly IRepository<PlanFeature> _planFeatureRepository;
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly IRepository<SubscriptionPayment> _paymentRepository;
        private readonly IRepository<SubscriptionPaymentLine> _paymentLineRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IPaymentProvider _paymentProvider;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeService _dateTime;

        public PurchaseFeatureAddOnCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<FeatureDefinition> featureRepository,
            IRepository<FeaturePrice> featurePriceRepository,
            IRepository<PlanFeature> planFeatureRepository,
            IRepository<BusinessFeatureAddOn> addOnRepository,
            IRepository<SubscriptionPayment> paymentRepository,
            IRepository<SubscriptionPaymentLine> paymentLineRepository,
            ISubscriptionPricingService pricing,
            IPaymentProvider paymentProvider,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork,
            IDateTimeService dateTime)
        {
            _businessRepository = businessRepository;
            _subscriptionRepository = subscriptionRepository;
            _featureRepository = featureRepository;
            _featurePriceRepository = featurePriceRepository;
            _planFeatureRepository = planFeatureRepository;
            _addOnRepository = addOnRepository;
            _paymentRepository = paymentRepository;
            _paymentLineRepository = paymentLineRepository;
            _pricing = pricing;
            _paymentProvider = paymentProvider;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<PurchaseFeatureAddOnResultDto>> Handle(
            PurchaseFeatureAddOnCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                return await _unitOfWork.ExecuteInTransactionAsync(async token =>
                {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(owned.Error!);

                if (request.Quantity < 1)
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        Error.Validation("Eklenti adedi en az 1 olmalıdır."));

                if (string.IsNullOrWhiteSpace(request.FeatureCode))
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        FeatureErrors.AddOnNotAvailable("Özellik kodu boş olamaz."));

                var features = await _featureRepository.FindAsync(
                    f => f.Code == request.FeatureCode && !f.IsDeleted,
                    cancellationToken);

                var feature = features.FirstOrDefault();

                if (feature is null || !feature.IsActive || feature.Kind == FeatureKind.Core)
                {
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        FeatureErrors.AddOnNotAvailable());
                }

                var now = _dateTime.UtcNow;

                if (request.IdempotencyKey?.Length > 128)
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(Error.Validation("İstek anahtarı çok uzun."));
                var purchaseId = Guid.NewGuid();
                if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
                {
                    var key = $"addon:{request.BusinessId:N}:{_currentUser.UserId:N}:{request.IdempotencyKey}";
                    purchaseId = new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)).AsSpan(0,16));
                    var prior = await _addOnRepository.GetByIdAsync(purchaseId,token);
                    if (prior != null)
                    {
                        var original = (await _paymentLineRepository.FindAsync(l => l.BusinessFeatureAddOnId == purchaseId
                            && l.LineType == SubscriptionPaymentLineType.AddOn && !l.IsDeleted, token)).OrderBy(l => l.CreatedAt).FirstOrDefault();
                        if (prior.BusinessId != request.BusinessId || prior.PurchasedBy != _currentUser.UserId ||
                            prior.FeatureId != feature.Id || prior.BillingPeriod != request.BillingPeriod || original?.Quantity != request.Quantity)
                            return Result<PurchaseFeatureAddOnResultDto>.Failure(Error.Conflict("Anahtar başka bir işlem için kullanıldı."));
                        var paid = await _paymentRepository.GetByIdAsync(original.PaymentId,token);
                        if (paid is null || paid.BusinessId != request.BusinessId || paid.Status != EnumSubscriptionPaymentStatus.Paid)
                            return Result<PurchaseFeatureAddOnResultDto>.Failure(Error.Conflict("Önceki ödeme tamamlanmadı veya iade edildi."));
                        return Result<PurchaseFeatureAddOnResultDto>.Success(new PurchaseFeatureAddOnResultDto
                        {
                            AddOn = SubscriptionMapping.ToAddOn(prior,feature),
                            Payment = SubscriptionMapping.ToPayment(paid,new[]{original})
                        });
                    }
                }

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => s.BusinessId == request.BusinessId && !s.IsDeleted,
                    cancellationToken);

                var subscription = subscriptions
                    .Where(s => s.IsActiveAt(now))
                    .OrderByDescending(s => s.StartAt)
                    .FirstOrDefault();

                if (subscription is null)
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        SubscriptionErrors.SubscriptionNotFound());

                if (subscription.BillingPeriod != request.BillingPeriod)
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        Error.Validation("Eklenti dönemi abonelik dönemiyle aynı olmalıdır."));

                if (request.Quantity != 1 && feature.Unit != FeatureUnit.Message)
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        Error.Validation("Yalnız mesaj eklentilerinde birden fazla adet alınabilir."));

                var existingAddOns = await _addOnRepository.FindAsync(
                    a => a.BusinessId == request.BusinessId
                        && a.FeatureId == feature.Id
                        && !a.IsDeleted
                        && (a.Status == BusinessFeatureAddOnStatus.Active
                            || a.Status == BusinessFeatureAddOnStatus.Scheduled
                            || a.Status == BusinessFeatureAddOnStatus.CoveredByPlan),
                    cancellationToken);

                if (existingAddOns.Count > 0)
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        FeatureErrors.AddOnAlreadyActive());

                var planIncludes = await IsIncludedInPlanAsync(
                    subscription.PlanId, feature.Id, cancellationToken);

                if (planIncludes)
                {
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        FeatureErrors.AddOnAlreadyActive("Bu özellik mevcut planınıza dahildir."));
                }

                var prices = await _featurePriceRepository.FindAsync(
                    p => p.FeatureId == feature.Id
                        && p.BillingPeriod == request.BillingPeriod
                        && !p.IsDeleted,
                    cancellationToken);

                var price = prices
                    .Where(p => p.IsValidAt(now))
                    .OrderByDescending(p => p.ValidFrom)
                    .FirstOrDefault();

                if (price is null)
                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        FeatureErrors.AddOnNotAvailable("Bu eklenti için geçerli bir fiyat tanımlı değil."));

                var startsAt = now;
                var endsAt = subscription.CurrentPeriodEnd ?? subscription.EndAt;

                if (!endsAt.HasValue || endsAt.Value <= now)
                {
                    var fallbackPeriod = _pricing.GetPeriod(request.BillingPeriod, now);
                    endsAt = fallbackPeriod.End;
                }

                var totalNet = Money.Round(price.NetAmount * request.Quantity);
                var totalVat = Money.VatFromNet(totalNet, price.VatRate);
                var totalGross = Money.Round(totalNet + totalVat);

                var addOn = new BusinessFeatureAddOn(
                    purchaseId,
                    request.BusinessId,
                    feature.Id,
                    price.Id,
                    request.BillingPeriod,
                    request.Quantity,
                    price.NetAmount,
                    price.VatRate,
                    price.GrossAmount,
                    price.Currency,
                    startsAt,
                    endsAt,
                    _currentUser.UserId ?? Guid.Empty);

                // PurchasedBy boş olamaz; OwnerScope authenticated olduğundan
                // UserId doludur, yine de güvenli varsayılan uygulanır.
                await _addOnRepository.AddAsync(addOn, cancellationToken);

                var payment = new SubscriptionPayment(
                    request.BusinessId,
                    subscription.Id,
                    null,
                    totalNet,
                    price.VatRate,
                    totalGross,
                    price.Currency,
                    request.BillingPeriod,
                    startsAt,
                    endsAt!.Value,
                    _paymentProvider.Name);

                await _paymentRepository.AddAsync(payment, cancellationToken);

                var line = new SubscriptionPaymentLine(
                    payment.Id,
                    SubscriptionPaymentLineType.AddOn,
                    $"{feature.Name} ({request.BillingPeriod})",
                    request.Quantity,
                    price.NetAmount,
                    price.VatRate,
                    feature.Id,
                    addOn.Id);

                await _paymentLineRepository.AddAsync(line, cancellationToken);

                // Benzersiz aktif eklenti kısıtını ödeme simülasyonundan önce doğrula.
                await _unitOfWork.SaveChangesAsync(token);
                var charge = await _paymentProvider.ChargeAsync(
                    new PaymentChargeRequest(
                        request.BusinessId,
                        subscription.Id,
                        totalGross,
                        price.Currency,
                        $"ADDON-{addOn.Id:N}",
                        $"{feature.Name} / {request.BillingPeriod}"),
                    cancellationToken);

                if (!charge.IsSuccess)
                {
                    payment.MarkFailed(charge.ErrorMessage);
                    addOn.Expire(now);

                    await _unitOfWork.SaveChangesAsync(cancellationToken);

                    return Result<PurchaseFeatureAddOnResultDto>.Failure(
                        charge.ErrorCode == PaymentProviderErrors.NotConfigured
                            ? SubscriptionErrors.ProviderNotConfigured()
                            : SubscriptionErrors.ProviderFailure(charge.ErrorCode, charge.ErrorMessage));
                }

                payment.MarkPaid(charge.TransactionId, now);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<PurchaseFeatureAddOnResultDto>.Success(new PurchaseFeatureAddOnResultDto
                {
                    AddOn = SubscriptionMapping.ToAddOn(addOn, feature),
                    Payment = SubscriptionMapping.ToPayment(payment, new[] { line })
                });
                }, System.Data.IsolationLevel.Serializable, cancellationToken);
            }
            catch (DomainException ex)
            {
                return Result<PurchaseFeatureAddOnResultDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<PurchaseFeatureAddOnResultDto>.Failure(
                    Error.Internal("Eklenti satın alınırken bir hata oluştu.", ex.Message));
            }
        }

        private async Task<bool> IsIncludedInPlanAsync(
            Guid planId,
            Guid featureId,
            CancellationToken cancellationToken)
        {
            var planFeatures = await _planFeatureRepository.FindAsync(
                p => p.PlanId == planId && p.FeatureId == featureId && !p.IsDeleted,
                cancellationToken);

            return planFeatures.Any(p => p.IsEnabled);
        }
    }
}
