using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Queries.GetMySubscription
{
    /// <summary>
    /// İşletme sahibinin kendi aboneliğini eklentiler ve toplam tutarlarla
    /// döndürür. Sahiplik <see cref="OwnerScope"/> ile doğrulanır; hesap
    /// yapılmaz, kilitli fiyat ve dönem alanları doğrudan taşınır.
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
        private readonly IRepository<BusinessFeatureAddOn>? _addOnRepository;
        private readonly IRepository<FeatureDefinition>? _featureRepository;

        public GetMySubscriptionQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionPlan> planRepository,
            ICurrentUserService currentUser,
            IDateTimeService dateTime,
            IRepository<BusinessFeatureAddOn>? addOnRepository = null,
            IRepository<FeatureDefinition>? featureRepository = null)
        {
            _businessRepository = businessRepository;
            _subscriptionRepository = subscriptionRepository;
            _planRepository = planRepository;
            _currentUser = currentUser;
            _dateTime = dateTime;
            _addOnRepository = addOnRepository;
            _featureRepository = featureRepository;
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

                var addOnSummaries = new List<AddOnSummaryDto>();

                if (_addOnRepository is not null)
                {
                    var addOns = await _addOnRepository.FindAsync(
                        a => a.BusinessId == request.BusinessId
                            && !a.IsDeleted
                            && a.Status != BusinessFeatureAddOnStatus.Expired
                            && a.Status != BusinessFeatureAddOnStatus.Cancelled,
                        cancellationToken);

                    var features = _featureRepository is null
                        ? new List<FeatureDefinition>()
                        : (await _featureRepository.FindAsync(
                            f => !f.IsDeleted,
                            cancellationToken)).ToList();

                    var featureById = features.ToDictionary(f => f.Id);

                    foreach (var addOn in addOns.OrderBy(a => a.CreatedAt))
                    {
                        featureById.TryGetValue(addOn.FeatureId, out var feature);
                        addOnSummaries.Add(SubscriptionMapping.ToAddOnSummary(addOn, feature));
                    }
                }

                var billableAddOns = addOnSummaries
                    .Where(a => a.Status == BusinessFeatureAddOnStatus.Active)
                    .ToList();

                var planNet = subscription.LockedNetAmount ?? 0m;
                var planGross = subscription.LockedGrossAmount ?? 0m;
                var planVat = Money.Round(planGross - planNet);

                var totalNet = Money.Round(planNet + billableAddOns.Sum(a => a.TotalNetAmount));
                var totalVat = Money.Round(planVat + billableAddOns.Sum(a => a.TotalVatAmount));
                var totalGross = Money.Round(planGross + billableAddOns.Sum(a => a.TotalGrossAmount));

                return Result<SubscriptionSummaryDto?>.Success(
                    SubscriptionMapping.ToSummary(
                        subscription,
                        plan,
                        now,
                        addOnSummaries,
                        totalNet,
                        totalVat,
                        totalGross));
            }
            catch (Exception ex)
            {
                return Result<SubscriptionSummaryDto?>.Failure(
                    Error.Internal("Abonelik getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
