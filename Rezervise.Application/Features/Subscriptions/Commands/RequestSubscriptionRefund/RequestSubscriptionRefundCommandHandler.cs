using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Commands.RequestSubscriptionRefund
{
    /// <summary>
    /// Yıllık abonelikte kullanılmayan tam aylar için iade talebi.
    /// Aylıkta iade yoktur. Tutar tek kuraldan
    /// (<see cref="ISubscriptionPricingService.CalculateRefund"/>) hesaplanır.
    /// </summary>
    public class RequestSubscriptionRefundCommand : IRequest<Result<SubscriptionRefundResultDto>>
    {
        public Guid BusinessId { get; set; }
        public Guid? SubscriptionId { get; set; }
        public Guid? PaymentId { get; set; }
    }

    public class RequestSubscriptionRefundCommandHandler
        : IRequestHandler<RequestSubscriptionRefundCommand, Result<SubscriptionRefundResultDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<SubscriptionPayment> _paymentRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IPaymentProvider _paymentProvider;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeService _dateTime;

        public RequestSubscriptionRefundCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionPayment> paymentRepository,
            ISubscriptionPricingService pricing,
            IPaymentProvider paymentProvider,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork,
            IDateTimeService dateTime)
        {
            _businessRepository = businessRepository;
            _subscriptionRepository = subscriptionRepository;
            _paymentRepository = paymentRepository;
            _pricing = pricing;
            _paymentProvider = paymentProvider;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<SubscriptionRefundResultDto>> Handle(
            RequestSubscriptionRefundCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<SubscriptionRefundResultDto>.Failure(owned.Error!);

                var now = _dateTime.UtcNow;

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => s.BusinessId == request.BusinessId
                        && !s.IsDeleted
                        && (request.SubscriptionId == null || s.Id == request.SubscriptionId),
                    cancellationToken);

                var subscription = subscriptions
                    .Where(s => s.IsActiveAt(now))
                    .OrderByDescending(s => s.StartAt)
                    .FirstOrDefault()
                    ?? subscriptions
                        .OrderByDescending(s => s.StartAt)
                        .FirstOrDefault();

                if (subscription is null)
                    return Result<SubscriptionRefundResultDto>.Failure(SubscriptionErrors.SubscriptionNotFound());

                var payments = await _paymentRepository.FindAsync(
                    p => p.BusinessId == request.BusinessId
                        && p.SubscriptionId == subscription.Id
                        && !p.IsDeleted
                        && !p.IsRefund
                        && p.Status == EnumSubscriptionPaymentStatus.Paid
                        && p.BillingPeriod == EnumBillingPeriod.Yearly,
                    cancellationToken);

                var payment = request.PaymentId.HasValue
                    ? payments.FirstOrDefault(p => p.Id == request.PaymentId.Value)
                    : payments.OrderByDescending(p => p.PaidAt ?? p.CreatedAt).FirstOrDefault();

                if (payment is null)
                {
                    return Result<SubscriptionRefundResultDto>.Failure(
                        SubscriptionErrors.RefundNotAllowed(
                            "İade edilebilir yıllık ödeme bulunamadı. Aylık aboneliklerde iade yapılmaz."));
                }

                var refundAmount = _pricing.CalculateRefund(
                    payment.BillingPeriod,
                    payment.GrossAmount,
                    payment.PeriodStart,
                    payment.PeriodEnd,
                    now);

                if (refundAmount <= 0)
                {
                    return Result<SubscriptionRefundResultDto>.Failure(
                        SubscriptionErrors.RefundNotAllowed(
                            "Kullanılmayan tam ay bulunmadığı için iade tutarı oluşmadı."));
                }

                var providerResult = await _paymentProvider.RefundAsync(
                    new PaymentRefundRequest(
                        request.BusinessId,
                        subscription.Id,
                        payment.ProviderTransactionId,
                        refundAmount,
                        payment.Currency,
                        $"REFUND-{payment.Id:N}"),
                    cancellationToken);

                if (!providerResult.IsSuccess)
                {
                    return Result<SubscriptionRefundResultDto>.Failure(
                        providerResult.ErrorCode == PaymentProviderErrors.NotConfigured
                            ? SubscriptionErrors.ProviderNotConfigured()
                            : SubscriptionErrors.ProviderFailure(
                                providerResult.ErrorCode,
                                providerResult.ErrorMessage));
                }

                var refund = SubscriptionPayment.CreateRefund(payment, refundAmount, now);
                await _paymentRepository.AddAsync(refund, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<SubscriptionRefundResultDto>.Success(new SubscriptionRefundResultDto
                {
                    PaymentId = payment.Id,
                    RefundPaymentId = refund.Id,
                    RefundAmount = refundAmount,
                    Currency = refund.Currency
                });
            }
            catch (DomainException ex)
            {
                return Result<SubscriptionRefundResultDto>.Failure(
                    SubscriptionErrors.RefundNotAllowed(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<SubscriptionRefundResultDto>.Failure(
                    Error.Internal("İade işlemi sırasında bir hata oluştu.", ex.Message));
            }
        }
    }
}
