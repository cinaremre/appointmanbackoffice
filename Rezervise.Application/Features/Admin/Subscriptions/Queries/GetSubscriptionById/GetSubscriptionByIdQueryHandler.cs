using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Queries.GetSubscriptionById
{
    /// <summary>Yöneticinin abonelik detayı (işletme kapsamından bağımsız).</summary>
    public class GetSubscriptionByIdQuery : IRequest<Result<SubscriptionSummaryDto>>
    {
        public Guid SubscriptionId { get; set; }
    }

    public class GetSubscriptionByIdQueryHandler
        : IRequestHandler<GetSubscriptionByIdQuery, Result<SubscriptionSummaryDto>>
    {
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IDateTimeService _dateTime;

        public GetSubscriptionByIdQueryHandler(
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionPlan> planRepository,
            IDateTimeService dateTime)
        {
            _subscriptionRepository = subscriptionRepository;
            _planRepository = planRepository;
            _dateTime = dateTime;
        }

        public async Task<Result<SubscriptionSummaryDto>> Handle(
            GetSubscriptionByIdQuery request,
            CancellationToken cancellationToken)
        {
            var subscription = await _subscriptionRepository.GetByIdAsync(
                request.SubscriptionId, cancellationToken);

            if (subscription is null)
                return Result<SubscriptionSummaryDto>.Failure(SubscriptionErrors.SubscriptionNotFound());

            var plan = await _planRepository.GetByIdAsync(subscription.PlanId, cancellationToken);

            return Result<SubscriptionSummaryDto>.Success(
                SubscriptionMapping.ToSummary(subscription, plan, _dateTime.UtcNow));
        }
    }
}
