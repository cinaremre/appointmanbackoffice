using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.Interfaces
{
    /// <summary>Fiyat dökümü: hesaplama sonucu tek taşıyıcı.</summary>
    public sealed record PriceBreakdown(
        decimal NetAmount,
        decimal VatRate,
        decimal VatAmount,
        decimal GrossAmount,
        string Currency);

    /// <summary>
    /// İşletmenin geçerli paketindeki personel limiti ve kullanım özeti.
    /// </summary>
    public sealed record EmployeeLimitInfo(
        Guid SubscriptionId,
        Guid PlanId,
        string PlanName,
        int MaxEmployeeCount,
        int ActiveEmployeeCount)
    {
        /// <summary>Aktif personel sayısı paket kapasitesine ulaştı mı?</summary>
        public bool IsLimitReached => ActiveEmployeeCount >= MaxEmployeeCount;
    }

    /// <summary>
    /// Abonelik fiyat, KDV, dönem, trial ve iade kurallarının tek kaynağı.
    /// Handler ve controller'lar hesap yapmaz; bu servisi çağırır.
    /// </summary>
    public interface ISubscriptionPricingService
    {
        /// <summary>KDV hariç tutar + oran → tam döküm.</summary>
        PriceBreakdown CalculateFromNet(
            decimal netAmount,
            decimal vatRate,
            string currency = Money.DefaultCurrency);

        /// <summary>KDV dahil tutar + oran → tam döküm.</summary>
        PriceBreakdown CalculateFromGross(
            decimal grossAmount,
            decimal vatRate,
            string currency = Money.DefaultCurrency);

        /// <summary>Verilen anda plan/dönem için geçerli fiyat satırı.</summary>
        Task<SubscriptionPlanPrice?> ResolveCurrentPriceAsync(
            Guid planId,
            EnumBillingPeriod billingPeriod,
            DateTime atUtc,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Aynı plan + dönem için tarih aralığı çakışmasını engeller.
        /// Çakışma varsa <c>PRICE_PERIOD_OVERLAP</c> domain kuralı fırlatılır.
        /// </summary>
        Task EnsureNoOverlapAsync(
            Guid planId,
            EnumBillingPeriod billingPeriod,
            DateTime validFrom,
            DateTime? validTo,
            Guid? excludePriceId = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// İade tutarı. Aylıkta 0; yıllıkta kullanılmayan tam ay ×
        /// (KDV dahil yıllık fiyat / 12). Yuvarlama <see cref="Money"/> kuralında.
        /// </summary>
        decimal CalculateRefund(
            EnumBillingPeriod billingPeriod,
            decimal grossAmount,
            DateTime periodStart,
            DateTime periodEnd,
            DateTime atUtc);

        /// <summary>Satın alma anında başlayan dönemin başlangıç/bitişi.</summary>
        (DateTime Start, DateTime End) GetPeriod(EnumBillingPeriod billingPeriod, DateTime atUtc);

        /// <summary>Aylık iptalde içinde bulunulan ayın sonu (UTC).</summary>
        DateTime GetEndOfMonth(DateTime atUtc);

        /// <summary>Sistem ayarından varsayılan trial gün sayısı.</summary>
        Task<int> GetDefaultTrialDaysAsync(CancellationToken cancellationToken = default);

        /// <summary>Fiyat dökümü listesinden toplam net/KDV/dahil tutarı hesaplar.</summary>
        PriceBreakdown CalculateTotals(
            IEnumerable<PriceBreakdown> lines,
            string currency = Money.DefaultCurrency);

        /// <summary>
        /// İşletmenin geçerli aboneliğine göre personel limitini döndürür.
        /// Abonelik veya plan yoksa null döner.
        /// </summary>
        Task<EmployeeLimitInfo?> GetEmployeeLimitAsync(
            Guid businessId,
            DateTime atUtc,
            CancellationToken cancellationToken = default);
    }
}
