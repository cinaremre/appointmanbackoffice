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

namespace Rezervise.Application.Features.Subscriptions.Commands.ChangeSubscriptionPlan
{
    /// <summary>
    /// İşletmenin paketini üst veya alt pakete değiştirir.
    /// <list type="bullet">
    /// <item>Üst paket: hedef paket bedeli Masterpass ile tahsil edilir;
    /// ödeme başarılıysa eski abonelik kapatılıp yenisi aktive edilir.</item>
    /// <item>Aylık alt paket: değişiklik dönem sonuna planlanır, mevcut
    /// abonelik o tarihte sona erecek şekilde iptal edilir.</item>
    /// <item>Yıllık alt paket: kullanılmayan süreden doğan kredi hesaplanır,
    /// yeni yıllık fiyattan düşülür ve kalan fark Masterpass ile tahsil edilir.</item>
    /// </list>
    /// Fiyat, KDV ve iade kuralları tek kaynaktan
    /// (<see cref="ISubscriptionPricingService"/>) gelir.
    /// </summary>
    public class ChangeSubscriptionPlanCommand : IRequest<Result<PlanChangeResultDto>>
    {
        public Guid BusinessId { get; set; }
        public Guid PlanId { get; set; }
        public EnumBillingPeriod BillingPeriod { get; set; } = EnumBillingPeriod.Monthly;
    }

    public class ChangeSubscriptionPlanCommandHandler
        : IRequestHandler<ChangeSubscriptionPlanCommand, Result<PlanChangeResultDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<SubscriptionPayment> _paymentRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IPaymentProvider _paymentProvider;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeService _dateTime;

        public ChangeSubscriptionPlanCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<SubscriptionPlan> planRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionPayment> paymentRepository,
            IRepository<Employee> employeeRepository,
            ISubscriptionPricingService pricing,
            IPaymentProvider paymentProvider,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork,
            IDateTimeService dateTime)
        {
            _businessRepository = businessRepository;
            _planRepository = planRepository;
            _subscriptionRepository = subscriptionRepository;
            _paymentRepository = paymentRepository;
            _employeeRepository = employeeRepository;
            _pricing = pricing;
            _paymentProvider = paymentProvider;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<PlanChangeResultDto>> Handle(
            ChangeSubscriptionPlanCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<PlanChangeResultDto>.Failure(owned.Error!);

                var targetPlan = await _planRepository.GetByIdAsync(request.PlanId, cancellationToken);

                if (targetPlan is null || targetPlan.IsDeleted)
                    return Result<PlanChangeResultDto>.Failure(
                        Error.NotFound("Paket", request.PlanId.ToString()));

                if (!targetPlan.IsActive)
                    return Result<PlanChangeResultDto>.Failure(
                        Error.BusinessRule("Seçilen paket aktif değil."));

                var now = _dateTime.UtcNow;

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => s.BusinessId == request.BusinessId && !s.IsDeleted,
                    cancellationToken);

                var current = subscriptions
                    .Where(s => s.IsActiveAt(now))
                    .OrderByDescending(s => s.StartAt)
                    .FirstOrDefault();

                if (current is null)
                    return Result<PlanChangeResultDto>.Failure(SubscriptionErrors.SubscriptionNotFound());

                if (current.PlanId == targetPlan.Id)
                    return Result<PlanChangeResultDto>.Failure(
                        Error.BusinessRule("İşletme zaten bu pakette."));

                var currentPlan = await _planRepository.GetByIdAsync(current.PlanId, cancellationToken);

                if (currentPlan is null)
                    return Result<PlanChangeResultDto>.Failure(SubscriptionErrors.SubscriptionNotFound());

                var isUpgrade = targetPlan.MaxEmployeeCount >= currentPlan.MaxEmployeeCount;

                // Alt paket, mevcut aktif personel sayısını karşılamalıdır.
                var activeEmployeeCount = await CountActiveEmployeesAsync(
                    request.BusinessId, now, cancellationToken);

                if (!isUpgrade && targetPlan.MaxEmployeeCount < activeEmployeeCount)
                {
                    return Result<PlanChangeResultDto>.Failure(
                        SubscriptionErrors.PlanEmployeeLimitExceeded(
                            activeEmployeeCount, targetPlan.MaxEmployeeCount));
                }

                var price = await _pricing.ResolveCurrentPriceAsync(
                    targetPlan.Id, request.BillingPeriod, now, cancellationToken);

                if (price is null)
                    return Result<PlanChangeResultDto>.Failure(SubscriptionErrors.PlanPriceNotFound());

                // Aylık abonelikte alt paket değişikliği dönem sonuna planlanır.
                if (!isUpgrade && current.BillingPeriod == EnumBillingPeriod.Monthly)
                {
                    return await ScheduleMonthlyDowngradeAsync(
                        request, targetPlan, price, current, now, cancellationToken);
                }

                // Yıllık abonelikte alt paket değişikliğinde kullanılmayan
                // süreden doğan kredi yeni tutardan düşülür.
                var credit = isUpgrade
                    ? 0m
                    : await CalculateCurrentCreditAsync(current, now, cancellationToken);

                return await ApplyImmediateChangeAsync(
                    request, targetPlan, price, current, subscriptions,
                    isUpgrade, credit, now, cancellationToken);
            }
            catch (DomainException ex)
            {
                return Result<PlanChangeResultDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<PlanChangeResultDto>.Failure(
                    Error.Internal("Paket değiştirilirken bir hata oluştu.", ex.Message));
            }
        }

        private async Task<int> CountActiveEmployeesAsync(
            Guid businessId,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var limit = await _pricing.GetEmployeeLimitAsync(businessId, now, cancellationToken);

            if (limit is not null)
                return limit.ActiveEmployeeCount;

            var employees = await _employeeRepository.FindAsync(
                e => e.BusinessId == businessId && e.IsActive && !e.IsDeleted,
                cancellationToken);

            return employees.Count;
        }

        private async Task<decimal> CalculateCurrentCreditAsync(
            BusinessSubscription current,
            DateTime now,
            CancellationToken cancellationToken)
        {
            if (current.BillingPeriod != EnumBillingPeriod.Yearly)
                return 0m;

            var payments = await _paymentRepository.FindAsync(
                p => p.SubscriptionId == current.Id
                    && !p.IsDeleted
                    && !p.IsRefund
                    && p.Status == EnumSubscriptionPaymentStatus.Paid
                    && p.BillingPeriod == EnumBillingPeriod.Yearly,
                cancellationToken);

            var payment = payments
                .OrderByDescending(p => p.PaidAt ?? p.CreatedAt)
                .FirstOrDefault();

            if (payment is null)
                return 0m;

            return _pricing.CalculateRefund(
                payment.BillingPeriod,
                payment.GrossAmount,
                payment.PeriodStart,
                payment.PeriodEnd,
                now);
        }

        private async Task<Result<PlanChangeResultDto>> ScheduleMonthlyDowngradeAsync(
            ChangeSubscriptionPlanCommand request,
            SubscriptionPlan targetPlan,
            SubscriptionPlanPrice price,
            BusinessSubscription current,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var effectiveAt = current.CurrentPeriodEnd
                ?? current.EndAt
                ?? _pricing.GetEndOfMonth(now);

            if (effectiveAt <= now)
                effectiveAt = _pricing.GetEndOfMonth(now);

            var periodEnd = request.BillingPeriod == EnumBillingPeriod.Yearly
                ? effectiveAt.AddYears(1)
                : effectiveAt.AddMonths(1);

            var scheduled = new BusinessSubscription(
                request.BusinessId,
                targetPlan.Id,
                effectiveAt,
                periodEnd,
                request.BillingPeriod);

            scheduled.Activate(effectiveAt, periodEnd);
            scheduled.LockPrice(
                price.Id,
                price.NetAmount,
                price.VatRate,
                price.GrossAmount,
                price.Currency,
                effectiveAt,
                periodEnd);

            // Önceki planlamalar varsa geçersiz kılınır.
            await ExpireFutureSubscriptionsAsync(request.BusinessId, now, cancellationToken);

            current.Cancel(now, effectiveAt);

            await _subscriptionRepository.AddAsync(scheduled, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result<PlanChangeResultDto>.Success(new PlanChangeResultDto
            {
                ChangeType = "Downgrade",
                EffectiveAt = effectiveAt,
                IsScheduled = true,
                CreditApplied = 0m,
                ChargeAmount = 0m,
                Currency = price.Currency,
                Subscription = SubscriptionMapping.ToSummary(scheduled, targetPlan, now),
                Payment = null
            });
        }

        private async Task<Result<PlanChangeResultDto>> ApplyImmediateChangeAsync(
            ChangeSubscriptionPlanCommand request,
            SubscriptionPlan targetPlan,
            SubscriptionPlanPrice price,
            BusinessSubscription current,
            IReadOnlyList<BusinessSubscription> subscriptions,
            bool isUpgrade,
            decimal credit,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var (periodStart, periodEnd) = _pricing.GetPeriod(request.BillingPeriod, now);

            // Yıllık alt pakette kredi yeni tutardan düşülür; kalan fark tahsil edilir.
            var chargeBreakdown = _pricing.CalculateFromGross(
                Math.Max(0m, Money.Round(price.GrossAmount - credit)),
                price.VatRate,
                price.Currency);

            var chargeAmount = chargeBreakdown.GrossAmount;

            var newSubscription = new BusinessSubscription(
                request.BusinessId,
                targetPlan.Id,
                periodStart,
                periodEnd,
                request.BillingPeriod);

            newSubscription.Activate(periodStart, periodEnd);

            await _subscriptionRepository.AddAsync(newSubscription, cancellationToken);

            SubscriptionPayment? payment = null;
            PaymentProviderResult? charge = null;

            if (chargeAmount > 0)
            {
                payment = new SubscriptionPayment(
                    request.BusinessId,
                    newSubscription.Id,
                    price.Id,
                    chargeBreakdown.NetAmount,
                    chargeBreakdown.VatRate,
                    chargeBreakdown.GrossAmount,
                    chargeBreakdown.Currency,
                    request.BillingPeriod,
                    periodStart,
                    periodEnd,
                    _paymentProvider.Name);

                await _paymentRepository.AddAsync(payment, cancellationToken);

                charge = await _paymentProvider.ChargeAsync(
                    new PaymentChargeRequest(
                        request.BusinessId,
                        newSubscription.Id,
                        chargeAmount,
                        chargeBreakdown.Currency,
                        $"PLAN-{newSubscription.Id:N}-{now:yyyyMMddHHmmss}",
                        $"{targetPlan.Name} / {request.BillingPeriod}"),
                    cancellationToken);
            }

            if (charge is not null && !charge.IsSuccess)
            {
                payment!.MarkFailed(charge.ErrorMessage);
                newSubscription.MarkExpired();

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<PlanChangeResultDto>.Failure(
                    charge.ErrorCode == PaymentProviderErrors.NotConfigured
                        ? SubscriptionErrors.ProviderNotConfigured()
                        : SubscriptionErrors.ProviderFailure(charge.ErrorCode, charge.ErrorMessage));
            }

            if (payment is not null)
                payment.MarkPaid(charge?.TransactionId, now);

            newSubscription.LockPrice(
                price.Id,
                price.NetAmount,
                price.VatRate,
                price.GrossAmount,
                price.Currency,
                periodStart,
                periodEnd);

            // Ödeme başarılı olduktan sonra eski abonelikler kapatılır.
            foreach (var subscription in subscriptions.Where(s => s.Id != newSubscription.Id))
            {
                if (subscription.Id == current.Id)
                {
                    subscription.TerminateForPlanChange(now);
                    await _subscriptionRepository.UpdateAsync(subscription, cancellationToken);
                }
                else if (subscription.IsActiveAt(now) || subscription.StartAt > now)
                {
                    subscription.MarkExpired();
                    await _subscriptionRepository.UpdateAsync(subscription, cancellationToken);
                }
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result<PlanChangeResultDto>.Success(new PlanChangeResultDto
            {
                ChangeType = isUpgrade ? "Upgrade" : "Downgrade",
                EffectiveAt = now,
                IsScheduled = false,
                CreditApplied = credit,
                ChargeAmount = chargeAmount,
                Currency = price.Currency,
                Subscription = SubscriptionMapping.ToSummary(newSubscription, targetPlan, now),
                Payment = payment is null ? null : SubscriptionMapping.ToPayment(payment)
            });
        }

        private async Task ExpireFutureSubscriptionsAsync(
            Guid businessId,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var future = await _subscriptionRepository.FindAsync(
                s => s.BusinessId == businessId
                    && !s.IsDeleted
                    && s.StartAt > now,
                cancellationToken);

            foreach (var subscription in future)
            {
                subscription.MarkExpired();
                await _subscriptionRepository.UpdateAsync(subscription, cancellationToken);
            }
        }
    }
}
