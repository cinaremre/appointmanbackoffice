using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Queries.GetMyAddOns
{
    /// <summary>İşletmenin eklenti kayıtları (aktif, planlanan ve kapsananlar).</summary>
    public class GetMyAddOnsQuery : IRequest<Result<IReadOnlyList<AddOnDto>>>
    {
        public Guid BusinessId { get; set; }
    }

    public class GetMyAddOnsQueryHandler
        : IRequestHandler<GetMyAddOnsQuery, Result<IReadOnlyList<AddOnDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly ICurrentUserService _currentUser;

        public GetMyAddOnsQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessFeatureAddOn> addOnRepository,
            IRepository<FeatureDefinition> featureRepository,
            ICurrentUserService currentUser)
        {
            _businessRepository = businessRepository;
            _addOnRepository = addOnRepository;
            _featureRepository = featureRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<IReadOnlyList<AddOnDto>>> Handle(
            GetMyAddOnsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<IReadOnlyList<AddOnDto>>.Failure(owned.Error!);

                var addOns = await _addOnRepository.FindAsync(
                    a => a.BusinessId == request.BusinessId && !a.IsDeleted,
                    cancellationToken);

                var features = await _featureRepository.FindAsync(
                    f => !f.IsDeleted,
                    cancellationToken);

                var featureById = features.ToDictionary(f => f.Id);

                var items = addOns
                    .OrderBy(a => StatusOrder(a.Status))
                    .ThenByDescending(a => a.CreatedAt)
                    .Select(a => SubscriptionMapping.ToAddOn(
                        a,
                        featureById.TryGetValue(a.FeatureId, out var feature) ? feature : null))
                    .ToList();

                return Result<IReadOnlyList<AddOnDto>>.Success(items);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<AddOnDto>>.Failure(
                    Error.Internal("Eklentiler getirilirken bir hata oluştu.", ex.Message));
            }
        }

        private static int StatusOrder(BusinessFeatureAddOnStatus status)
            => status switch
            {
                BusinessFeatureAddOnStatus.Active => 0,
                BusinessFeatureAddOnStatus.Scheduled => 1,
                BusinessFeatureAddOnStatus.CoveredByPlan => 2,
                BusinessFeatureAddOnStatus.Cancelled => 3,
                _ => 4
            };
    }
}
