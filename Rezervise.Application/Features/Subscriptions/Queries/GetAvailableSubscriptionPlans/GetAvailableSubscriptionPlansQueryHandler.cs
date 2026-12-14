using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Queries.GetAvailableSubscriptionPlans
{
    /// <summary>
    /// Geçerli tarihte satın alınabilir planları ve fiyat dökümünü döndürür.
    /// Hesaplama <see cref="ISubscriptionPricingService"/> üzerinden yapılır;
    /// UI yalnızca gelen net/KDV/dahil tutarları gösterir.
    /// </summary>
    public class GetAvailableSubscriptionPlansQuery
        : IRequest<Result<IReadOnlyList<SubscriptionPlanOfferDto>>>
    {
        /// <summary>İsteğe bağlı dönem filtresi.</summary>
        public EnumBillingPeriod? BillingPeriod { get; set; }
    }

    public class GetAvailableSubscriptionPlansQueryHandler
        : IRequestHandler<GetAvailableSubscriptionPlansQuery, Result<IReadOnlyList<SubscriptionPlanOfferDto>>>
    {
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<SubscriptionPlanPrice> _priceRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IDateTimeService _dateTime;

        public GetAvailableSubscriptionPlansQueryHandler(
            IRepository<SubscriptionPlan> planRepository,
            IRepository<SubscriptionPlanPrice> priceRepository,
            ISubscriptionPricingService pricing,
            IDateTimeService dateTime)
        {
            _planRepository = planRepository;
            _priceRepository = priceRepository;
            _pricing = pricing;
            _dateTime = dateTime;
        }

        public async Task<Result<IReadOnlyList<SubscriptionPlanOfferDto>>> Handle(
            GetAvailableSubscriptionPlansQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var now = _dateTime.UtcNow;

                var plans = await _planRepository.FindAsync(
                    p => p.IsActive && !p.IsDeleted,
                    cancellationToken);

                if (plans.Count == 0)
                    return Result<IReadOnlyList<SubscriptionPlanOfferDto>>.Success(Array.Empty<SubscriptionPlanOfferDto>());

                var planIds = plans.Select(p => p.Id).ToArray();

                var prices = await _priceRepository.FindAsync(
                    p => planIds.Contains(p.PlanId) && !p.IsDeleted,
                    cancellationToken);

                var offers = new List<SubscriptionPlanOfferDto>();

                foreach (var plan in plans.OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    var validPrices = prices
                        .Where(p => p.PlanId == plan.Id)
                        .Where(p => request.BillingPeriod is null || p.BillingPeriod == request.BillingPeriod)
                        .Where(p => p.IsValidAt(now))
                        .OrderBy(p => p.BillingPeriod)
                        .ThenByDescending(p => p.ValidFrom);

                    foreach (var price in validPrices)
                    {
                        var breakdown = _pricing.CalculateFromNet(
                            price.NetAmount,
                            price.VatRate,
                            price.Currency);

                        offers.Add(new SubscriptionPlanOfferDto
                        {
                            PlanId = plan.Id,
                            PlanName = plan.Name,
                            MaxEmployeeCount = plan.MaxEmployeeCount,
                            BillingPeriod = price.BillingPeriod,
                            PriceId = price.Id,
                            NetAmount = breakdown.NetAmount,
                            VatRate = breakdown.VatRate,
                            VatAmount = breakdown.VatAmount,
                            GrossAmount = breakdown.GrossAmount,
                            Currency = breakdown.Currency,
                            ValidFrom = price.ValidFrom,
                            ValidTo = price.ValidTo
                        });
                    }
                }

                return Result<IReadOnlyList<SubscriptionPlanOfferDto>>.Success(offers);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<SubscriptionPlanOfferDto>>.Failure(
                    Error.Internal("Abonelik paketleri getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
