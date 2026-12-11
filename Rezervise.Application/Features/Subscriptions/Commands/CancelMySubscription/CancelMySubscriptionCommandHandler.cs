using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Commands.CancelMySubscription
{
    /// <summary>
    /// Aboneliği içinde bulunulan ayın sonu itibarıyla iptal eder.
    /// Kayıt silinmez; <c>CancelEffectiveAt</c> tarihine kadar erişim sürer.
    /// </summary>
    public class CancelMySubscriptionCommand : IRequest<Result<SubscriptionSummaryDto>>
    {
        public Guid BusinessId { get; set; }
    }

    public class CancelMySubscriptionCommandHandler
        : IRequestHandler<CancelMySubscriptionCommand, Result<SubscriptionSummaryDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeService _dateTime;

        public CancelMySubscriptionCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionPlan> planRepository,
            ISubscriptionPricingService pricing,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork,
            IDateTimeService dateTime)
        {
            _businessRepository = businessRepository;
            _subscriptionRepository = subscriptionRepository;
            _planRepository = planRepository;
            _pricing = pricing;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<SubscriptionSummaryDto>> Handle(
            CancelMySubscriptionCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<SubscriptionSummaryDto>.Failure(owned.Error!);

                var now = _dateTime.UtcNow;

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => s.BusinessId == request.BusinessId && !s.IsDeleted,
                    cancellationToken);

                var subscription = subscriptions
                    .Where(s => s.IsActiveAt(now))
                    .OrderByDescending(s => s.StartAt)
                    .FirstOrDefault();

                if (subscription is null)
                    return Result<SubscriptionSummaryDto>.Failure(SubscriptionErrors.SubscriptionNotFound());

                var effectiveAt = subscription.CurrentPeriodEnd ?? _pricing.GetEndOfMonth(now);

                // Zaten bu dönem sonunda iptal edilmişse tekrar işlem yapılmaz.
                if (subscription.CancelEffectiveAt.HasValue
                    && subscription.CancelEffectiveAt.Value <= effectiveAt)
                {
                    var currentPlan = await _planRepository.GetByIdAsync(subscription.PlanId, cancellationToken);
                    return Result<SubscriptionSummaryDto>.Success(
                        SubscriptionMapping.ToSummary(subscription, currentPlan, now));
                }

                subscription.Cancel(now, effectiveAt);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                var plan = await _planRepository.GetByIdAsync(subscription.PlanId, cancellationToken);

                return Result<SubscriptionSummaryDto>.Success(
                    SubscriptionMapping.ToSummary(subscription, plan, now));
            }
            catch (DomainException ex)
            {
                return Result<SubscriptionSummaryDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<SubscriptionSummaryDto>.Failure(
                    Error.Internal("Abonelik iptal edilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
