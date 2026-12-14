using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Queries.GetMySubscription
{
    /// <summary>
    /// İşletme sahibinin kendi aboneliğini döndürür. Sahiplik
    /// <see cref="OwnerScope"/> ile doğrulanır; hesap yapılmaz, kilitli
    /// fiyat ve dönem alanları doğrudan taşınır.
    /// </summary>
    public class GetMySubscriptionQuery : IRequest<Result<SubscriptionSummaryDto?>>
    {
        public Guid BusinessId { get; set; }
    }

    public class GetMySubscriptionQueryHandler
        : IRequestHandler<GetMySubscriptionQuery, Result<SubscriptionSummaryDto?>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeService _dateTime;

        public GetMySubscriptionQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionPlan> planRepository,
            ICurrentUserService currentUser,
            IDateTimeService dateTime)
        {
            _businessRepository = businessRepository;
            _subscriptionRepository = subscriptionRepository;
            _planRepository = planRepository;
            _currentUser = currentUser;
            _dateTime = dateTime;
        }

        public async Task<Result<SubscriptionSummaryDto?>> Handle(
            GetMySubscriptionQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<SubscriptionSummaryDto?>.Failure(owned.Error!);

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => s.BusinessId == request.BusinessId && !s.IsDeleted,
                    cancellationToken);

                var now = _dateTime.UtcNow;

                // Gelecek tarihli planlanmış abonelik varsa mevcut (aktif)
                // abonelik önceliklidir; planlanan kayıt özette görünmez.
                var subscription = subscriptions
                    .Where(s => s.IsActiveAt(now))
                    .OrderByDescending(s => s.StartAt)
                    .FirstOrDefault()
                    ?? subscriptions
                        .OrderByDescending(s => s.StartAt)
                        .FirstOrDefault();

                if (subscription is null)
                    return Result<SubscriptionSummaryDto?>.Success(null);

                var plan = await _planRepository.GetByIdAsync(subscription.PlanId, cancellationToken);

                return Result<SubscriptionSummaryDto?>.Success(
                    SubscriptionMapping.ToSummary(subscription, plan, now));
            }
            catch (Exception ex)
            {
                return Result<SubscriptionSummaryDto?>.Failure(
                    Error.Internal("Abonelik getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
