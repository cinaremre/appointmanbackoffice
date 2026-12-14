using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Queries.GetAdminSubscriptionPlans
{
    /// <summary>
    /// Planları ve özelliklerini birleştirip döndürür. İlk sürümde uç
    /// koleksiyon tamamen belleke çekilip eşlenir; plan sayısı düşük
    /// öldüğündan (doküman 13) bu kabul edilebilir.
    /// </summary>
    public class GetAdminSubscriptionPlansQueryHandler
        : IRequestHandler<GetAdminSubscriptionPlansQuery, Result<IReadOnlyList<AdminSubscriptionPlanDto>>>
    {
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<PlanFeature> _planFeatureRepository;
        private readonly IRepository<FeatureDefinition> _featureDefinitionRepository;
        private readonly IRepository<SubscriptionPlanPrice>? _priceRepository;

        public GetAdminSubscriptionPlansQueryHandler(
            IRepository<SubscriptionPlan> planRepository,
            IRepository<PlanFeature> planFeatureRepository,
            IRepository<FeatureDefinition> featureDefinitionRepository,
            IRepository<SubscriptionPlanPrice>? priceRepository = null)
        {
            _planRepository = planRepository;
            _planFeatureRepository = planFeatureRepository;
            _featureDefinitionRepository = featureDefinitionRepository;
            _priceRepository = priceRepository;
        }

        public async Task<Result<IReadOnlyList<AdminSubscriptionPlanDto>>> Handle(
            GetAdminSubscriptionPlansQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                // 1. Planlar, plan-özellik kayıtları ve özellik tanımları.
                var plans = await _planRepository.FindAsync(p => !p.IsDeleted, cancellationToken);
                var planFeatures = await _planFeatureRepository.FindAsync(f => !f.IsDeleted, cancellationToken);
                var definitions = await _featureDefinitionRepository.FindAsync(d => !d.IsDeleted, cancellationToken);

                var prices = _priceRepository is null
                    ? Array.Empty<SubscriptionPlanPrice>()
                    : (await _priceRepository.FindAsync(p => !p.IsDeleted, cancellationToken)).ToArray();

                var definitionById = definitions.ToDictionary(d => d.Id);

                // 2. Plan bazında özellik eşleşmesi; tanımı silinmiş satırlar atlanır.
                var result = plans
                    .OrderBy(p => p.Name, StringComparer.Ordinal)
                    .Select(plan => new AdminSubscriptionPlanDto
                    {
                        Id = plan.Id,
                        Name = plan.Name,
                        Price = plan.Price,
                        Currency = plan.Currency,
                        BillingPeriod = plan.BillingPeriod,
                        MaxEmployeeCount = plan.MaxEmployeeCount,
                        IsActive = plan.IsActive,
                        Features = planFeatures
                            .Where(pf => pf.PlanId == plan.Id)
                            .Where(pf => definitionById.ContainsKey(pf.FeatureId))
                            .Select(pf => new AdminPlanFeatureDto
                            {
                                FeatureCode = definitionById[pf.FeatureId].Code,
                                IsEnabled = pf.IsEnabled,
                                IncludedQuota = pf.IncludedQuota
                            })
                            .ToList(),
                        Prices = prices
                            .Where(p => p.PlanId == plan.Id)
                            .OrderByDescending(p => p.ValidFrom)
                            .Select(p => new AdminSubscriptionPlanPriceDto
                            {
                                Id = p.Id,
                                BillingPeriod = p.BillingPeriod,
                                NetAmount = p.NetAmount,
                                VatRate = p.VatRate,
                                GrossAmount = p.GrossAmount,
                                Currency = p.Currency,
                                ValidFrom = p.ValidFrom,
                                ValidTo = p.ValidTo,
                                IsActive = p.IsActive
                            })
                            .ToList()
                    })
                    .ToList();

                return Result<IReadOnlyList<AdminSubscriptionPlanDto>>.Success(result);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<AdminSubscriptionPlanDto>>.Failure(
                    Error.Internal("Planlar getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
