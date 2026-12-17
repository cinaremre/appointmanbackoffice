using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Common.Features
{
    /// <summary>
    /// Handler'ların özellik kapısı için ortak giriş noktası. Feature kapalıysa
    /// FEATURE_NOT_ENABLED, kota bittiyse FEATURE_QUOTA_EXCEEDED döner.
    /// Kapı geçilmeden hiçbir yan etki (mesaj, kayıt, sayaç) üretilmemelidir.
    /// </summary>
    public static class FeatureGuard
    {
        public static Task<Result> EnsureAsync(
            this IFeatureAccessService featureAccess,
            Guid businessId,
            string featureCode,
            CancellationToken cancellationToken = default)
            => featureAccess.EnsureEnabledAsync(businessId, featureCode, cancellationToken);

        public static Task<Result> ConsumeAsync(
            this IFeatureAccessService featureAccess,
            Guid businessId,
            string featureCode,
            int quantity = 1,
            CancellationToken cancellationToken = default)
            => featureAccess.EnsureAndConsumeAsync(businessId, featureCode, quantity, cancellationToken);
    }
}
