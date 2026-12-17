using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;

namespace Rezervise.Application.Common.Interfaces
{
    /// <summary>
    /// İşletme bazında özellik erişim kararı (doküman Modül 14 + prompt §0.4).
    /// Öncelik sırası: aktif BusinessFeatureOverride > aktif BusinessFeatureAddOn >
    /// aktif abonelik planındaki PlanFeature > Core varsayılanı > erişim yok.
    /// BusinessFeaturePreference yalnızca hakkı olan opsiyonel özelliği
    /// operasyonel olarak kapatabilir; Core için etkisizdir.
    /// </summary>
    public interface IFeatureAccessService
    {
        /// <summary>
        /// İşletme için özelliğin aktif olup olmadığını belirler.
        /// </summary>
        /// <param name="businessId">İşletme ID'si.</param>
        /// <param name="featureCode">FeatureCodes sabitindeki özellik kodu.</param>
        /// <param name="ct">İptal belirteci.</param>
        /// <returns>Özellik erişime açıksa true.</returns>
        Task<bool> IsEnabledAsync(Guid businessId, string featureCode, CancellationToken ct = default);

        /// <summary>
        /// Effektif erişim kararını kaynak, kota ve kullanım bilgisiyle birlikte döndürür.
        /// </summary>
        Task<FeatureAccessResult> GetAsync(Guid businessId, string featureCode, CancellationToken ct = default);

        /// <summary>
        /// Dönemsel kotadan miktar ayırmaya çalışır. Kotaya dahil
        /// FeatureUsage kaydını upsert eder; asım varsa false döner
        /// ve sayacı değiştirmeden bırakır.
        /// </summary>
        /// <param name="businessId">İşletme ID'si.</param>
        /// <param name="featureCode">FeatureCodes sabitindeki özellik kodu.</param>
        /// <param name="quantity">Ayrılacak miktar.</param>
        /// <param name="ct">İptal belirteci.</param>
        /// <returns>Rezervasyon başarılıysa true; kota asıldıysa veya özellik kapalıysa false.</returns>
        Task<bool> TryReserveQuotaAsync(Guid businessId, string featureCode, int quantity, CancellationToken ct = default);

        /// <summary>
        /// Özellik kapalıysa FEATURE_NOT_ENABLED döndürür.
        /// </summary>
        Task<Result> EnsureEnabledAsync(Guid businessId, string featureCode, CancellationToken ct = default);

        /// <summary>
        /// Özellik kapalıysa FEATURE_NOT_ENABLED, kota yetersizse
        /// FEATURE_QUOTA_EXCEEDED döndürür; aksi halde kotayı tüketir.
        /// </summary>
        Task<Result> EnsureAndConsumeAsync(
            Guid businessId,
            string featureCode,
            int quantity = 1,
            CancellationToken ct = default);
    }
}
