using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Queries.GetAddOnCatalog
{
    /// <summary>
    /// Satın alınabilir add-on kataloğu: fiyat, kota, planda dahil olma ve
    /// mevcut eklenti durumu tek listede döner.
    /// </summary>
    public class GetAddOnCatalogQuery : IRequest<Result<IReadOnlyList<AddOnCatalogItemDto>>>
    {
        public Guid BusinessId { get; set; }
    }

    public class GetAddOnCatalogQueryHandler
        : IRequestHandler<GetAddOnCatalogQuery, Result<IReadOnlyList<AddOnCatalogItemDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<FeaturePrice> _featurePriceRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<PlanFeature> _planFeatureRepository;
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeService _dateTime;
        private readonly IRepository<Employee>? _employeeRepository;

        public GetAddOnCatalogQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<FeatureDefinition> featureRepository,
            IRepository<FeaturePrice> featurePriceRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<PlanFeature> planFeatureRepository,
            IRepository<BusinessFeatureAddOn> addOnRepository,
            ICurrentUserService currentUser,
            IDateTimeService dateTime,
            IRepository<Employee>? employeeRepository = null)
        {
            _businessRepository = businessRepository;
            _featureRepository = featureRepository;
            _featurePriceRepository = featurePriceRepository;
            _subscriptionRepository = subscriptionRepository;
            _planFeatureRepository = planFeatureRepository;
            _addOnRepository = addOnRepository;
            _currentUser = currentUser;
            _dateTime = dateTime;
            _employeeRepository = employeeRepository;
        }

        public async Task<Result<IReadOnlyList<AddOnCatalogItemDto>>> Handle(
            GetAddOnCatalogQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = _employeeRepository is null
                    ? await OwnerScope.FindOwnedBusinessAsync(
                        _businessRepository, _currentUser, request.BusinessId, cancellationToken)
                    : await BusinessMembership.EnsureMemberAsync(
                        _businessRepository, _employeeRepository, _currentUser,
                        request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<IReadOnlyList<AddOnCatalogItemDto>>.Failure(owned.Error!);

                var now = _dateTime.UtcNow;

                var features = (await _featureRepository.FindAsync(
                        f => !f.IsDeleted && f.IsActive && f.Kind == FeatureKind.AddOn,
                        cancellationToken))
                    .OrderBy(f => f.SortOrder)
                    .ThenBy(f => f.Name)
                    .ToList();

                var featureIds = features.Select(f => f.Id).ToHashSet();

                var prices = (await _featurePriceRepository.FindAsync(
                        p => !p.IsDeleted && !p.IsDeleted,
                        cancellationToken))
                    .Where(p => featureIds.Contains(p.FeatureId) && p.IsValidAt(now))
                    .ToList();

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => s.BusinessId == request.BusinessId && !s.IsDeleted,
                    cancellationToken);

                var activeSubscription = subscriptions
                    .Where(s => s.IsActiveAt(now))
                    .OrderByDescending(s => s.StartAt)
                    .FirstOrDefault();

                var planFeatureIds = new HashSet<Guid>();

                if (activeSubscription is not null)
                {
                    var planFeatures = await _planFeatureRepository.FindAsync(
                        p => p.PlanId == activeSubscription.PlanId && p.IsEnabled && !p.IsDeleted,
                        cancellationToken);

                    planFeatureIds = planFeatures.Select(p => p.FeatureId).ToHashSet();
                }

                var addOns = await _addOnRepository.FindAsync(
                    a => a.BusinessId == request.BusinessId && !a.IsDeleted,
                    cancellationToken);

                var activeByFeature = addOns
                    .Where(a => a.Status == BusinessFeatureAddOnStatus.Active
                        || a.Status == BusinessFeatureAddOnStatus.Scheduled
                        || a.Status == BusinessFeatureAddOnStatus.CoveredByPlan)
                    .GroupBy(a => a.FeatureId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.CreatedAt).First());

                var items = new List<AddOnCatalogItemDto>();

                foreach (var feature in features)
                {
                    var includedInPlan = planFeatureIds.Contains(feature.Id);
                    activeByFeature.TryGetValue(feature.Id, out var activeAddOn);

                    var monthly = prices
                        .Where(p => p.FeatureId == feature.Id && p.BillingPeriod == EnumBillingPeriod.Monthly)
                        .OrderByDescending(p => p.ValidFrom)
                        .FirstOrDefault();

                    var yearly = prices
                        .Where(p => p.FeatureId == feature.Id && p.BillingPeriod == EnumBillingPeriod.Yearly)
                        .OrderByDescending(p => p.ValidFrom)
                        .FirstOrDefault();

                    items.Add(new AddOnCatalogItemDto
                    {
                        FeatureId = feature.Id,
                        Code = feature.Code,
                        Name = feature.Name,
                        Description = feature.Description,
                        Unit = feature.Unit,
                        DefaultQuota = feature.DefaultQuota,
                        GroupName = feature.GroupName,
                        MonthlyPrice = monthly is null ? null : SubscriptionMapping.ToAddOnPrice(monthly),
                        YearlyPrice = yearly is null ? null : SubscriptionMapping.ToAddOnPrice(yearly),
                        IncludedInPlan = includedInPlan,
                        Purchased = includedInPlan || activeAddOn is not null,
                        ActiveAddOnId = activeAddOn?.Id,
                        ActiveAddOnStatus = activeAddOn?.Status
                    });
                }

                return Result<IReadOnlyList<AddOnCatalogItemDto>>.Success(items);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<AddOnCatalogItemDto>>.Failure(
                    Error.Internal("Eklenti kataloğu getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
