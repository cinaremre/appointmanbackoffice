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

namespace Rezervise.Application.Features.Subscriptions.Commands.PurchaseSubscription
{
    /// <summary>
    /// Mobil ödeme ile abonelik satın alma / dönem yenileme.
    /// Sağlayıcı yapılandırılmadıysa ödeme kaydı başarısız işaretlenir ve
    /// <c>PROVIDER_NOT_CONFIGURED</c> döner; hiçbir istisna dışarı taşmaz.
    /// </summary>
    public class PurchaseSubscriptionCommand : IRequest<Result<PurchaseSubscriptionResultDto>>
    {
        /// <summary>Route'tan gelen işletme; gövdedeki değerin yerine geçer.</summary>
        public Guid BusinessId { get; set; }
        public Guid PlanId { get; set; }
        public EnumBillingPeriod BillingPeriod { get; set; } = EnumBillingPeriod.Monthly;

        /// <summary>İlk kez abone olan işletme için ücretsiz trial başlatır.</summary>
        public bool UseTrial { get; set; }
    }

    public class PurchaseSubscriptionCommandHandler
        : IRequestHandler<PurchaseSubscriptionCommand, Result<PurchaseSubscriptionResultDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<SubscriptionPayment> _paymentRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IPaymentProvider _paymentProvider;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeService _dateTime;
        private readonly IRepository<SubscriptionPaymentLine>? _paymentLineRepository;
        private readonly IRepository<BusinessFeatureAddOn>? _addOnRepository;
        private readonly IRepository<FeatureDefinition>? _featureRepository;
        private readonly IRepository<PlanFeature>? _planFeatureRepository;

        public PurchaseSubscriptionCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<SubscriptionPlan> planRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionPayment> paymentRepository,
            ISubscriptionPricingService pricing,
            IPaymentProvider paymentProvider,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork,
            IDateTimeService dateTime,
            IRepository<SubscriptionPaymentLine>? paymentLineRepository = null,
            IRepository<BusinessFeatureAddOn>? addOnRepository = null,
            IRepository<FeatureDefinition>? featureRepository = null,
            IRepository<PlanFeature>? planFeatureRepository = null)
        {
            _businessRepository = businessRepository;
            _planRepository = planRepository;
            _subscriptionRepository = subscriptionRepository;
            _paymentRepository = paymentRepository;
            _pricing = pricing;
            _paymentProvider = paymentProvider;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
            _paymentLineRepository = paymentLineRepository;
            _addOnRepository = addOnRepository;
            _featureRepository = featureRepository;
            _planFeatureRepository = planFeatureRepository;
        }

        public async Task<Result<PurchaseSubscriptionResultDto>> Handle(
            PurchaseSubscriptionCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<PurchaseSubscriptionResultDto>.Failure(owned.Error!);

                var plan = await _planRepository.GetByIdAsync(request.PlanId, cancellationToken);

                if (plan is null)
                    return Result<PurchaseSubscriptionResultDto>.Failure(
                        Error.NotFound("Plan", request.PlanId.ToString()));

                if (!plan.IsActive)
                    return Result<PurchaseSubscriptionResultDto>.Failure(
                        Error.BusinessRule("Seçilen plan aktif değil."));

                var now = _dateTime.UtcNow;

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => s.BusinessId == request.BusinessId && !s.IsDeleted,
                    cancellationToken);

                var latest = subscriptions
                    .Where(s => s.IsActiveAt(now))
                    .OrderByDescending(s => s.StartAt)
                    .FirstOrDefault()
                    ?? subscriptions
                        .OrderByDescending(s => s.StartAt)
                        .FirstOrDefault();

                // 1. Ücretsiz trial: yalnızca işletme daha önce hiç abone olmadıysa.
                if (request.UseTrial && latest is null)
                {
                    var trialDays = await _pricing.GetDefaultTrialDaysAsync(cancellationToken);
                    var trial = new BusinessSubscription(
                        request.BusinessId,
                        plan.Id,
                        now,
                        now.AddDays(trialDays),
                        request.BillingPeriod);

                    trial.StartTrial(now.AddDays(trialDays), now);

                    await _subscriptionRepository.AddAsync(trial, cancellationToken);
                    await _unitOfWork.SaveChangesAsync(cancellationToken);

                    return Result<PurchaseSubscriptionResultDto>.Success(new PurchaseSubscriptionResultDto
                    {
                        Subscription = SubscriptionMapping.ToSummary(trial, plan, now),
                        Payment = null,
                        StartedTrial = true
                    });
                }

                var price = await _pricing.ResolveCurrentPriceAsync(
                    plan.Id, request.BillingPeriod, now, cancellationToken);

                if (price is null)
                {
                    return Result<PurchaseSubscriptionResultDto>.Failure(
                        Error.BusinessRule("Seçilen plan ve dönem için geçerli fiyat tanımlı değil."));
                }

                var (periodStart, periodEnd) = _pricing.GetPeriod(request.BillingPeriod, now);

                // 2. Aynı plan için mevcut kayıt varsa dönem yenilenir; yoksa yeni kayıt.
                BusinessSubscription subscription;
                var isRenewal = false;

                if (latest is not null
                    && latest.PlanId == plan.Id
                    && latest.Status != EnumSubscriptionStatus.Expired)
                {
                    isRenewal = true;
                    subscription = latest;
                    subscription.StartNewPeriod(periodStart, periodEnd);
                    subscription.Activate(periodStart, periodEnd);

                    // Planlanmış (gelecek tarihli) paket değişiklikleri iptal edilir.
                    await ExpireFutureSubscriptionsAsync(subscriptions, subscription.Id, now, cancellationToken);
                }
                else
                {
                    // Aynı anda tek geçerli abonelik kuralı.
                    foreach (var active in subscriptions.Where(s => s.Status is
                                 EnumSubscriptionStatus.Trial or EnumSubscriptionStatus.Active or EnumSubscriptionStatus.PastDue))
                    {
                        active.MarkExpired();
                        await _subscriptionRepository.UpdateAsync(active, cancellationToken);
                    }

                    subscription = new BusinessSubscription(
                        request.BusinessId,
                        plan.Id,
                        periodStart,
                        periodEnd,
                        request.BillingPeriod);

                    await _subscriptionRepository.AddAsync(subscription, cancellationToken);
                }

                // Dönem yenilemede aktif add-on'lar plan satırıyla aynı ödemeye eklenir.
                var addOnsToBill = new List<BusinessFeatureAddOn>();
                var coveredOnSuccess = new List<BusinessFeatureAddOn>();
                var addOnsToExpire = new List<BusinessFeatureAddOn>();

                if (isRenewal && _addOnRepository is not null)
                {
                    var activeAddOns = await _addOnRepository.FindAsync(
                        a => a.BusinessId == request.BusinessId
                            && !a.IsDeleted
                            && (a.Status == BusinessFeatureAddOnStatus.Active
                                || a.Status == BusinessFeatureAddOnStatus.CoveredByPlan),
                        cancellationToken);

                    var includedFeatureIds = new HashSet<Guid>();
                    if (_planFeatureRepository is not null)
                    {
                        var planFeatures = await _planFeatureRepository.FindAsync(
                            p => p.PlanId == plan.Id && p.IsEnabled && !p.IsDeleted,
                            cancellationToken);
                        includedFeatureIds = planFeatures.Select(p => p.FeatureId).ToHashSet();
                    }

                    foreach (var addOn in activeAddOns)
                    {
                        if (addOn.CancelAtPeriodEnd)
                        {
                            addOnsToExpire.Add(addOn);
                            continue;
                        }
                        if (addOn.Status == BusinessFeatureAddOnStatus.CoveredByPlan)
                        {
                            if (includedFeatureIds.Contains(addOn.FeatureId))
                                continue;

                            // Yeni dönemde plan kapsamı dışında kalan eklenti yeniden faturalanır.

                            addOnsToBill.Add(addOn);
                            continue;
                        }

                        if (includedFeatureIds.Contains(addOn.FeatureId))
                        {
                            // Üst plan kapsamına giren eklenti bu dönem faturalanmaz.
                            coveredOnSuccess.Add(addOn);
                            continue;
                        }

                        addOnsToBill.Add(addOn);
                    }
                }

                var featureNames = new Dictionary<Guid, string>();

                if (addOnsToBill.Count > 0 && _featureRepository is not null)
                {
                    var features = await _featureRepository.FindAsync(
                        f => !f.IsDeleted,
                        cancellationToken);

                    featureNames = features.ToDictionary(f => f.Id, f => f.Name);
                }

                var lineInputs = new List<(
                    SubscriptionPaymentLineType Type,
                    string Description,
                    int Quantity,
                    decimal UnitNetAmount,
                    decimal VatRate,
                    Guid? FeatureId,
                    Guid? AddOnId)>
                {
                    (SubscriptionPaymentLineType.Plan, plan.Name, 1, price.NetAmount, price.VatRate, null, null)
                };

                foreach (var addOn in addOnsToBill)
                {
                    var featureName = featureNames.TryGetValue(addOn.FeatureId, out var name)
                        ? name
                        : "Eklenti";

                    lineInputs.Add((
                        SubscriptionPaymentLineType.AddOn,
                        $"{featureName} ({addOn.BillingPeriod})",
                        addOn.NextQuantity ?? addOn.Quantity,
                        addOn.UnitNetAmount,
                        addOn.VatRate,
                        addOn.FeatureId,
                        addOn.Id));
                }

                var lineBreakdowns = lineInputs.Select(line =>
                {
                    var lineNet = Money.Round(line.UnitNetAmount * line.Quantity);
                    var lineVat = Money.VatFromNet(lineNet, line.VatRate);
                    var lineGross = Money.Round(lineNet + lineVat);

                    return new PriceBreakdown(
                        lineNet, line.VatRate, lineVat, lineGross, price.Currency);
                }).ToList();

                var totals = _pricing.CalculateTotals(lineBreakdowns, price.Currency);

                var payment = new SubscriptionPayment(
                    request.BusinessId,
                    subscription.Id,
                    price.Id,
                    totals.NetAmount,
                    totals.VatRate,
                    totals.GrossAmount,
                    price.Currency,
                    request.BillingPeriod,
                    periodStart,
                    periodEnd,
                    _paymentProvider.Name);

                await _paymentRepository.AddAsync(payment, cancellationToken);

                var savedLines = new List<SubscriptionPaymentLine>();
                if (_paymentLineRepository is not null)
                {
                    foreach (var input in lineInputs)
                    {
                        var paymentLine = new SubscriptionPaymentLine(
                            payment.Id,
                            input.Type,
                            input.Description,
                            input.Quantity,
                            input.UnitNetAmount,
                            input.VatRate,
                            input.FeatureId,
                            input.AddOnId);
                        savedLines.Add(paymentLine);
                        await _paymentLineRepository.AddAsync(paymentLine, cancellationToken);
                    }
                }

                // 3. Sağlayıcı çağrısı: hata sonuçtur, istisna değil.
                var charge = await _paymentProvider.ChargeAsync(
                    new PaymentChargeRequest(
                        request.BusinessId,
                        subscription.Id,
                        totals.GrossAmount,
                        price.Currency,
                        $"SUB-{subscription.Id:N}-{now:yyyyMMddHHmmss}",
                        $"{plan.Name} / {request.BillingPeriod}"),
                    cancellationToken);

                if (!charge.IsSuccess)
                {
                    payment.MarkFailed(charge.ErrorMessage);

                    if (latest is null || latest.Id != subscription.Id || latest.Status == EnumSubscriptionStatus.Expired)
                        subscription.MarkExpired();

                    await _unitOfWork.SaveChangesAsync(cancellationToken);

                    return Result<PurchaseSubscriptionResultDto>.Failure(
                        charge.ErrorCode == PaymentProviderErrors.NotConfigured
                            ? SubscriptionErrors.ProviderNotConfigured()
                            : SubscriptionErrors.ProviderFailure(charge.ErrorCode, charge.ErrorMessage));
                }

                payment.MarkPaid(charge.TransactionId, now);
                subscription.LockPrice(
                    price.Id,
                    price.NetAmount,
                    price.VatRate,
                    price.GrossAmount,
                    price.Currency,
                    periodStart,
                    periodEnd);

                if (_addOnRepository is not null)
                {
                    foreach (var addOn in addOnsToBill)
                    {
                        if (addOn.Status == BusinessFeatureAddOnStatus.CoveredByPlan) addOn.Reactivate(now);
                        addOn.RenewPeriod(periodEnd);
                        await _addOnRepository.UpdateAsync(addOn, cancellationToken);
                    }

                    foreach (var covered in coveredOnSuccess)
                    {
                        covered.MarkCoveredByPlan(now);
                        await _addOnRepository.UpdateAsync(covered, cancellationToken);
                    }

                    foreach (var addOn in addOnsToExpire)
                    {
                        addOn.Expire(now);
                        await _addOnRepository.UpdateAsync(addOn, cancellationToken);
                    }
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<PurchaseSubscriptionResultDto>.Success(new PurchaseSubscriptionResultDto
                {
                    Subscription = SubscriptionMapping.ToSummary(subscription, plan, now),
                    Payment = SubscriptionMapping.ToPayment(payment, savedLines),
                    StartedTrial = false
                });
            }
            catch (DomainException ex)
            {
                return Result<PurchaseSubscriptionResultDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<PurchaseSubscriptionResultDto>.Failure(
                    Error.Internal("Abonelik satın alınırken bir hata oluştu.", ex.Message));
            }
        }

        /// <summary>
        /// Gelecek tarihli planlanmış abonelikleri iptal eder. Aynı anda
        /// yalnızca tek geçerli abonelik kuralının korunması içindir.
        /// </summary>
        private async Task ExpireFutureSubscriptionsAsync(
            IReadOnlyList<BusinessSubscription> subscriptions,
            Guid keepId,
            DateTime now,
            CancellationToken cancellationToken)
        {
            foreach (var subscription in subscriptions.Where(s => s.Id != keepId && s.StartAt > now))
            {
                if (subscription.Status == EnumSubscriptionStatus.Expired)
                    continue;

                subscription.MarkExpired();
                await _subscriptionRepository.UpdateAsync(subscription, cancellationToken);
            }
        }
    }
}
