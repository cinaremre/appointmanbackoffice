using Rezervise.Application.Common.Authorization;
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

namespace Rezervise.Application.Features.Subscriptions.Commands.CancelFeatureAddOn
{
    /// <summary>
    /// Eklenti iptali. Varsayılan davranış dönem sonunda iptaldir
    /// (CancelAtPeriodEnd=true); anında iptal ve orantılı iade yalnızca
    /// platform yöneticisi tarafından kullanılabilir.
    /// </summary>
    public class CancelFeatureAddOnCommand : IRequest<Result<CancelFeatureAddOnResultDto>>
    {
        public Guid BusinessId { get; set; }
        public Guid AddOnId { get; set; }

        /// <summary>Yalnızca admin: hemen kapat ve kullanılmayan süre için iade satırı üret.</summary>
        public bool Immediate { get; set; }
    }

    public class CancelFeatureAddOnCommandHandler
        : IRequestHandler<CancelFeatureAddOnCommand, Result<CancelFeatureAddOnResultDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly IRepository<SubscriptionPayment> _paymentRepository;
        private readonly IRepository<SubscriptionPaymentLine> _paymentLineRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IPaymentProvider _paymentProvider;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeService _dateTime;

        public CancelFeatureAddOnCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<FeatureDefinition> featureRepository,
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
            _addOnRepository = addOnRepository;
            _paymentRepository = paymentRepository;
            _paymentLineRepository = paymentLineRepository;
            _pricing = pricing;
            _paymentProvider = paymentProvider;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<CancelFeatureAddOnResultDto>> Handle(
            CancelFeatureAddOnCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var isAdmin = CallerAuthorization.IsAdministrator(_currentUser) || _currentUser.IsInRole("PlatformAdmin");

                if (isAdmin)
                {
                    var business = await _businessRepository.GetByIdAsync(request.BusinessId, cancellationToken);

                    if (business is null || business.IsDeleted)
                        return Result<CancelFeatureAddOnResultDto>.Failure(
                            Error.NotFound("İşletme", request.BusinessId.ToString()));
                }
                else
                {
                    var owned = await OwnerScope.FindOwnedBusinessAsync(
                        _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                    if (owned.IsFailure)
                        return Result<CancelFeatureAddOnResultDto>.Failure(owned.Error!);
                }

                if (request.Immediate && !isAdmin)
                {
                    return Result<CancelFeatureAddOnResultDto>.Failure(
                        Error.Forbidden("Anında iptal yalnızca platform yöneticisi tarafından yapılabilir."));
                }

                var addOn = await _addOnRepository.GetByIdAsync(request.AddOnId, cancellationToken);

                if (addOn is null || addOn.IsDeleted || addOn.BusinessId != request.BusinessId)
                    return Result<CancelFeatureAddOnResultDto>.Failure(
                        Error.NotFound("Eklenti", request.AddOnId.ToString()));

                if (addOn.Status is BusinessFeatureAddOnStatus.Cancelled or BusinessFeatureAddOnStatus.Expired)
                    return Result<CancelFeatureAddOnResultDto>.Failure(
                        Error.BusinessRule("Eklenti zaten sona ermiş."));

                var features = await _featureRepository.FindAsync(
                    f => f.Id == addOn.FeatureId && !f.IsDeleted,
                    cancellationToken);

                var feature = features.FirstOrDefault();
                var now = _dateTime.UtcNow;

                if (!request.Immediate)
                {
                    if (addOn.CancelAtPeriodEnd)
                        return Result<CancelFeatureAddOnResultDto>.Failure(
                            FeatureErrors.AddOnCancelScheduled());

                    var effectiveAt = addOn.EndsAt
                        ?? await ResolveSubscriptionPeriodEndAsync(request.BusinessId, now, cancellationToken)
                        ?? _pricing.GetEndOfMonth(now);

                    if (effectiveAt <= now)
                        effectiveAt = _pricing.GetEndOfMonth(now);

                    addOn.ScheduleCancel(now, effectiveAt);
                    await _unitOfWork.SaveChangesAsync(cancellationToken);

                    return Result<CancelFeatureAddOnResultDto>.Success(new CancelFeatureAddOnResultDto
                    {
                        AddOn = SubscriptionMapping.ToAddOn(addOn, feature)
                    });
                }

                // ===== Admin: anında iptal + orantılı iade =====
                var paid = await FindOriginalAddOnPaymentAsync(addOn.Id,cancellationToken);
                var originalPayment = paid?.Payment;
                var originalPeriodEnd = originalPayment?.PeriodEnd ?? addOn.EndsAt ?? now;
                var totalDays = (originalPeriodEnd - (originalPayment?.PeriodStart ?? addOn.StartsAt)).TotalDays;
                var remainingDays = (originalPeriodEnd - now).TotalDays;
                var ratio = totalDays > 0
                    ? Math.Clamp((decimal)(remainingDays / totalDays), 0m, 1m)
                    : 0m;

                var refundGross = Money.Round((paid?.Line.GrossAmount ?? 0m) * ratio);

                // Yuvarlama farkını KDV dahil tutarla hizala.
                var refundNet = Money.NetFromGross(refundGross, addOn.VatRate);
                refundGross = Money.Round(refundNet + Money.VatFromNet(refundNet, addOn.VatRate));

                SubscriptionPayment? refundPayment = null;
                SubscriptionPaymentLine? refundLine = null;

                if (refundGross > 0)
                {
                    if (originalPayment is not null)
                    {
                        var providerResult = await _paymentProvider.RefundAsync(
                            new PaymentRefundRequest(
                                request.BusinessId,
                                originalPayment.SubscriptionId,
                                originalPayment.ProviderTransactionId,
                                refundGross,
                                addOn.Currency,
                                $"ADDON-REFUND-{addOn.Id:N}"),
                            cancellationToken);

                        if (!providerResult.IsSuccess)
                        {
                            return Result<CancelFeatureAddOnResultDto>.Failure(
                                providerResult.ErrorCode == PaymentProviderErrors.NotConfigured
                                    ? SubscriptionErrors.ProviderNotConfigured()
                                    : SubscriptionErrors.ProviderFailure(
                                        providerResult.ErrorCode, providerResult.ErrorMessage));
                        }

                        refundPayment = SubscriptionPayment.CreateRefund(
                            originalPayment, refundGross, now, addOn.VatRate);
                        await _paymentRepository.AddAsync(refundPayment, cancellationToken);

                        refundLine = new SubscriptionPaymentLine(
                            refundPayment.Id,
                            SubscriptionPaymentLineType.Proration,
                            $"Eklenti iadesi - {feature?.Name ?? addOn.FeatureId.ToString()}",
                            1,
                            Money.NetFromGross(refundGross, addOn.VatRate),
                            addOn.VatRate,
                            addOn.FeatureId,
                            addOn.Id);

                        await _paymentLineRepository.AddAsync(refundLine, cancellationToken);
                    }
                }

                addOn.CancelImmediately(now);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<CancelFeatureAddOnResultDto>.Success(new CancelFeatureAddOnResultDto
                {
                    AddOn = SubscriptionMapping.ToAddOn(addOn, feature),
                    RefundPayment = refundPayment is null
                        ? null
                        : SubscriptionMapping.ToPayment(
                            refundPayment,
                            refundLine is null ? null : new[] { refundLine })
                });
            }
            catch (DomainException ex)
            {
                return Result<CancelFeatureAddOnResultDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<CancelFeatureAddOnResultDto>.Failure(
                    Error.Internal("Eklenti iptal edilirken bir hata oluştu.", ex.Message));
            }
        }

        private async Task<DateTime?> ResolveSubscriptionPeriodEndAsync(
            Guid businessId,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var subscriptions = await _subscriptionRepository.FindAsync(
                s => s.BusinessId == businessId && !s.IsDeleted,
                cancellationToken);

            var active = subscriptions
                .Where(s => s.IsActiveAt(now))
                .OrderByDescending(s => s.StartAt)
                .FirstOrDefault();

            return active?.CurrentPeriodEnd ?? active?.EndAt;
        }

        private async Task<(SubscriptionPayment Payment, SubscriptionPaymentLine Line)?> FindOriginalAddOnPaymentAsync(
            Guid addOnId,
            CancellationToken cancellationToken)
        {
            var lines = await _paymentLineRepository.FindAsync(
                l => l.BusinessFeatureAddOnId == addOnId
                    && l.LineType == SubscriptionPaymentLineType.AddOn
                    && !l.IsDeleted,
                cancellationToken);

            foreach (var line in lines.OrderByDescending(l => l.CreatedAt))
            {
                var payment = await _paymentRepository.GetByIdAsync(line.PaymentId, cancellationToken);

                if (payment is not null
                    && !payment.IsDeleted
                    && !payment.IsRefund
                    && payment.Status == EnumSubscriptionPaymentStatus.Paid)
                {
                    return (payment,line);
                }
            }

            return null;
        }
    }
}
