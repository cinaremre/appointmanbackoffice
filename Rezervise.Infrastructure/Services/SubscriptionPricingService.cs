using Rezervise.Application.Common.Interfaces;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Infrastructure.Services
{
    /// <summary>
    /// Abonelik fiyat/KDV/dönem/trial/iade kurallarının tek uygulaması.
    /// Yuvarlama <see cref="Money"/> üzerinden yapılır; fiyat aralığı
    /// çakışması burada engellenir.
    /// </summary>
    public class SubscriptionPricingService : ISubscriptionPricingService
    {
        /// <summary>Varsayılan trial gün sayısı ayar anahtarı.</summary>
        public const string DefaultTrialDaysKey = "Subscription.DefaultTrialDays";

        /// <summary>Ayar yoksa kullanılan trial gün sayısı.</summary>
        public const int FallbackTrialDays = 14;

        /// <summary>Fiyat aralığı çakışma hata kodu.</summary>
        public const string PricePeriodOverlapCode = "PRICE_PERIOD_OVERLAP";

        private readonly IRepository<SubscriptionPlanPrice> _priceRepository;
        private readonly IRepository<SystemSetting> _settingRepository;
        private readonly IRepository<BusinessSubscription>? _subscriptionRepository;
        private readonly IRepository<SubscriptionPlan>? _planRepository;
        private readonly IRepository<Employee>? _employeeRepository;

        public SubscriptionPricingService(
            IRepository<SubscriptionPlanPrice> priceRepository,
            IRepository<SystemSetting> settingRepository,
            IRepository<BusinessSubscription>? subscriptionRepository = null,
            IRepository<SubscriptionPlan>? planRepository = null,
            IRepository<Employee>? employeeRepository = null)
        {
            _priceRepository = priceRepository;
            _settingRepository = settingRepository;
            _subscriptionRepository = subscriptionRepository;
            _planRepository = planRepository;
            _employeeRepository = employeeRepository;
        }

        public PriceBreakdown CalculateFromNet(
            decimal netAmount,
            decimal vatRate,
            string currency = Money.DefaultCurrency)
        {
            ValidateVatRate(vatRate);
            var roundedNet = Money.Round(netAmount);
            var vat = Money.VatFromNet(roundedNet, vatRate);
            var gross = Money.Round(roundedNet + vat);

            return new PriceBreakdown(roundedNet, vatRate, vat, gross, NormalizeCurrency(currency));
        }

        public PriceBreakdown CalculateFromGross(
            decimal grossAmount,
            decimal vatRate,
            string currency = Money.DefaultCurrency)
        {
            ValidateVatRate(vatRate);
            var roundedGross = Money.Round(grossAmount);
            var net = Money.NetFromGross(roundedGross, vatRate);
            var vat = Money.Round(roundedGross - net);

            return new PriceBreakdown(net, vatRate, vat, roundedGross, NormalizeCurrency(currency));
        }

        public async Task<SubscriptionPlanPrice?> ResolveCurrentPriceAsync(
            Guid planId,
            EnumBillingPeriod billingPeriod,
            DateTime atUtc,
            CancellationToken cancellationToken = default)
        {
            if (planId == Guid.Empty)
                return null;

            atUtc = DateTime.SpecifyKind(atUtc, DateTimeKind.Utc);

            var prices = await _priceRepository.FindAsync(
                p => p.PlanId == planId
                    && p.BillingPeriod == billingPeriod
                    && !p.IsDeleted,
                cancellationToken);

            return prices
                .Where(p => p.IsValidAt(atUtc))
                .OrderByDescending(p => p.ValidFrom)
                .FirstOrDefault();
        }

        public async Task EnsureNoOverlapAsync(
            Guid planId,
            EnumBillingPeriod billingPeriod,
            DateTime validFrom,
            DateTime? validTo,
            Guid? excludePriceId = null,
            CancellationToken cancellationToken = default)
        {
            validFrom = DateTime.SpecifyKind(validFrom, DateTimeKind.Utc);
            validTo = validTo.HasValue
                ? DateTime.SpecifyKind(validTo.Value, DateTimeKind.Utc)
                : null;

            if (validTo.HasValue && validTo.Value <= validFrom)
                throw new DomainException("Fiyat geçerlilik sonu başlangıçtan sonra olmalıdır.");

            var prices = await _priceRepository.FindAsync(
                p => p.PlanId == planId
                    && p.BillingPeriod == billingPeriod
                    && !p.IsDeleted
                    && (excludePriceId == null || p.Id != excludePriceId.Value),
                cancellationToken);

            var newEnd = validTo ?? DateTime.MaxValue;

            var overlaps = prices.Any(p =>
            {
                var existingEnd = p.ValidTo ?? DateTime.MaxValue;
                return validFrom < existingEnd && p.ValidFrom < newEnd;
            });

            if (overlaps)
            {
                throw new DomainException(
                    $"{PricePeriodOverlapCode}: Aynı plan ve dönem için bu tarih aralığı başka bir fiyatla çakışıyor.");
            }
        }

        public decimal CalculateRefund(
            EnumBillingPeriod billingPeriod,
            decimal grossAmount,
            DateTime periodStart,
            DateTime periodEnd,
            DateTime atUtc)
        {
            // Aylık abonelikte iade yoktur (tek kural).
            if (billingPeriod != EnumBillingPeriod.Yearly)
                return 0m;

            if (grossAmount <= 0)
                return 0m;

            atUtc = DateTime.SpecifyKind(atUtc, DateTimeKind.Utc);
            periodStart = DateTime.SpecifyKind(periodStart, DateTimeKind.Utc);
            periodEnd = DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc);

            if (atUtc >= periodEnd)
                return 0m;

            // İçinde bulunulan ay kullanılmış sayılır; iade bir sonraki
            // tam aydan itibaren hesaplanır.
            var firstUnusedMonth = new DateTime(atUtc.Year, atUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc)
                .AddMonths(1);

            if (firstUnusedMonth < periodStart)
                firstUnusedMonth = new DateTime(periodStart.Year, periodStart.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            var unusedMonths = 0;
            for (var month = firstUnusedMonth;
                 month.AddMonths(1) <= periodEnd;
                 month = month.AddMonths(1))
            {
                unusedMonths++;
            }

            if (unusedMonths <= 0)
                return 0m;

            var monthlyUnit = Money.Round(grossAmount / 12m);
            var refund = Money.Round(monthlyUnit * unusedMonths);

            return Math.Min(refund, Money.Round(grossAmount));
        }

        public (DateTime Start, DateTime End) GetPeriod(EnumBillingPeriod billingPeriod, DateTime atUtc)
        {
            var start = DateTime.SpecifyKind(atUtc, DateTimeKind.Utc);

            var end = billingPeriod == EnumBillingPeriod.Yearly
                ? start.AddYears(1)
                : start.AddMonths(1);

            return (start, end);
        }

        public DateTime GetEndOfMonth(DateTime atUtc)
        {
            atUtc = DateTime.SpecifyKind(atUtc, DateTimeKind.Utc);

            return new DateTime(atUtc.Year, atUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc)
                .AddMonths(1);
        }

        public async Task<int> GetDefaultTrialDaysAsync(CancellationToken cancellationToken = default)
        {
            var settings = await _settingRepository.FindAsync(
                s => s.Key == DefaultTrialDaysKey && !s.IsDeleted,
                cancellationToken);

            var value = settings.FirstOrDefault()?.Value;

            if (int.TryParse(value, out var days) && days is > 0 and <= 365)
                return days;

            return FallbackTrialDays;
        }

        public PriceBreakdown CalculateTotals(
            IEnumerable<PriceBreakdown> lines,
            string currency = Money.DefaultCurrency)
        {
            var list = lines?.ToList() ?? new List<PriceBreakdown>();

            if (list.Count == 0)
                return new PriceBreakdown(0m, 0m, 0m, 0m, NormalizeCurrency(currency));

            var net = Money.Round(list.Sum(l => l.NetAmount));
            var vat = Money.Round(list.Sum(l => l.VatAmount));
            var gross = Money.Round(list.Sum(l => l.GrossAmount));
            var effectiveVatRate = net > 0
                ? Math.Round(vat / net * 100m, 2, MidpointRounding.AwayFromZero)
                : list[0].VatRate;

            return new PriceBreakdown(
                net,
                effectiveVatRate,
                vat,
                gross,
                NormalizeCurrency(list[0].Currency));
        }

        public async Task<EmployeeLimitInfo?> GetEmployeeLimitAsync(
            Guid businessId,
            DateTime atUtc,
            CancellationToken cancellationToken = default)
        {
            if (_subscriptionRepository is null
                || _planRepository is null
                || _employeeRepository is null)
            {
                return null;
            }

            atUtc = DateTime.SpecifyKind(atUtc, DateTimeKind.Utc);

            var subscriptions = await _subscriptionRepository.FindAsync(
                s => s.BusinessId == businessId && !s.IsDeleted,
                cancellationToken);

            var current = subscriptions
                .Where(s => s.IsActiveAt(atUtc))
                .OrderByDescending(s => s.StartAt)
                .FirstOrDefault();

            if (current is null)
                return null;

            var plan = await _planRepository.GetByIdAsync(current.PlanId, cancellationToken);

            if (plan is null || plan.IsDeleted)
                return null;

            var employees = await _employeeRepository.FindAsync(
                e => e.BusinessId == businessId && e.IsActive && !e.IsDeleted,
                cancellationToken);

            return new EmployeeLimitInfo(
                current.Id,
                plan.Id,
                plan.Name,
                plan.MaxEmployeeCount,
                employees.Count);
        }

        private static void ValidateVatRate(decimal vatRate)
        {
            if (vatRate < 0 || vatRate > 100)
                throw new DomainException("KDV oranı 0-100 arasında olmalıdır.");
        }

        private static string NormalizeCurrency(string? currency)
        {
            if (string.IsNullOrWhiteSpace(currency))
                return Money.DefaultCurrency;

            return currency.Trim().ToUpperInvariant();
        }
    }
}
