using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Commands.CreatePlan
{
    public class CreatePlanCommandHandler : IRequestHandler<CreatePlanCommand, Result<Guid>>
    {
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<PlanFeature> _planFeatureRepository;
        private readonly IRepository<FeatureDefinition> _featureDefinitionRepository;
        private readonly IRepository<SubscriptionPlanPrice> _priceRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IWorkflowAuditSink _auditSink;
        private readonly IDateTimeService _dateTime;

        public CreatePlanCommandHandler(
            IRepository<SubscriptionPlan> planRepository,
            IRepository<PlanFeature> planFeatureRepository,
            IRepository<FeatureDefinition> featureDefinitionRepository,
            IRepository<SubscriptionPlanPrice> priceRepository,
            ISubscriptionPricingService pricing,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IWorkflowAuditSink auditSink,
            IDateTimeService dateTime)
        {
            _planRepository = planRepository;
            _planFeatureRepository = planFeatureRepository;
            _featureDefinitionRepository = featureDefinitionRepository;
            _priceRepository = priceRepository;
            _pricing = pricing;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _dateTime = dateTime;
        }

        public async Task<Result<Guid>> Handle(CreatePlanCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Yetki: plan tanımlamak platform yöneticisi işidir.
                if (!CallerAuthorization.IsAdministrator(_currentUser))
                    return Result<Guid>.Failure(Error.Forbidden("Plan oluşturma yalnız platform yöneticileri içindir."));

                // 2. Özellik tanımları doğrulanır; olmayan özellik plana eklenemez.
                var featureIds = request.Features.Select(f => f.FeatureId).Distinct().ToList();
                var definitions = await _featureDefinitionRepository.FindAsync(
                    d => featureIds.Contains(d.Id) && !d.IsDeleted,
                    cancellationToken);

                var missing = featureIds.Except(definitions.Select(d => d.Id)).ToList();
                if (missing.Count > 0)
                {
                    return Result<Guid>.Failure(Error.Validation(
                        "Bazı özellik tanımları bulunamadı.",
                        $"Eksik özellikler: {string.Join(", ", missing)}"));
                }

                // 3. Plan oluştur.
                var plan = new SubscriptionPlan(
                    request.Name,
                    request.Price,
                    request.Currency,
                    request.BillingPeriod);

                await _planRepository.AddAsync(plan, cancellationToken);

                // 3b. İlk fiyat satırı: plan fiyatı KDV hariç kabul edilir;
                // KDV dahil tutar tek kuraldan (Money) hesaplanır. Admin
                // sonraki fiyatları fiyat uçlarından yönetir.
                var breakdown = _pricing.CalculateFromNet(plan.Price, Domain.Common.Money.DefaultVatRate, plan.Currency);

                var price = new SubscriptionPlanPrice(
                    plan.Id,
                    plan.BillingPeriod,
                    breakdown.NetAmount,
                    breakdown.VatRate,
                    _dateTime.UtcNow,
                    validTo: null,
                    currency: breakdown.Currency);

                await _priceRepository.AddAsync(price, cancellationToken);

                // 4. Plan özellikleri oluştur.
                foreach (var feature in request.Features)
                {
                    var planFeature = new PlanFeature(
                        plan.Id,
                        feature.FeatureId,
                        feature.IsEnabled,
                        feature.IncludedQuota);

                    await _planFeatureRepository.AddAsync(planFeature, cancellationToken);
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // 5. Denetim kaydı.
                _auditSink.Record(
                    "Subscription.PlanCreated",
                    Guid.NewGuid(),
                    plan.Id,
                    $"Name={plan.Name}; Price={plan.Price} {plan.Currency}; Features={request.Features.Count}");

                return Result<Guid>.Success(plan.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Plan oluşturulurken bir hata oluştu.", ex.Message));
            }
        }
    }
}
