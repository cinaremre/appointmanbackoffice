using Rezervise.Domain.Common;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Platform başına (ios / android) mobil uygulama sürüm kuralı.
    /// Zorunlu güncelleme eşiği (MinVersion), en güncel sürüm (LatestVersion),
    /// mağaza bağlantısı ve kullanıcıya gösterilecek mesajları taşır.
    /// Değişiklikler uygulama yayınlanmadan backoffice üzerinden yönetilir.
    /// </summary>
    public class AppUpdatePolicy : BaseEntity
    {
        public const int MaxPlatformLength = 10;
        public const int MaxVersionLength = 32;
        public const int MaxStoreUrlLength = 500;
        public const int MaxMessageLength = 1000;

        public const string ActionNone = "none";
        public const string ActionForce = "force";
        public const string ActionOptional = "optional";

        public string Platform { get; private set; } = string.Empty;
        public string MinVersion { get; private set; } = string.Empty;
        public string LatestVersion { get; private set; } = string.Empty;
        public string StoreUrl { get; private set; } = string.Empty;
        public string ForceMessage { get; private set; } = string.Empty;
        public string OptionalMessage { get; private set; } = string.Empty;
        public bool IsActive { get; private set; }

        private AppUpdatePolicy() { } // EF Core

        public AppUpdatePolicy(
            string platform,
            string minVersion,
            string latestVersion,
            string storeUrl,
            string? forceMessage,
            string? optionalMessage,
            bool isActive)
            : base(Guid.NewGuid())
        {
            if (!AppUpdateRules.TryNormalizePlatform(platform, out var normalized))
                throw new DomainException("Platform yalnızca 'ios' veya 'android' olabilir.");

            Platform = normalized;
            Apply(minVersion, latestVersion, storeUrl, forceMessage, optionalMessage, isActive);
        }

        public void Update(
            string minVersion,
            string latestVersion,
            string storeUrl,
            string? forceMessage,
            string? optionalMessage,
            bool isActive)
            => Apply(minVersion, latestVersion, storeUrl, forceMessage, optionalMessage, isActive);

        /// <summary>
        /// Verilen mevcut sürüme göre sunucu tarafında uygulanacak aksiyonu hesaplar.
        /// Pasif kuralda her zaman <see cref="ActionNone"/> döner.
        /// </summary>
        public string ComputeAction(string currentVersion)
        {
            if (!IsActive)
                return ActionNone;

            if (AppUpdateRules.CompareVersions(currentVersion, MinVersion) < 0)
                return ActionForce;

            if (AppUpdateRules.CompareVersions(currentVersion, LatestVersion) < 0)
                return ActionOptional;

            return ActionNone;
        }

        private void Apply(
            string minVersion,
            string latestVersion,
            string storeUrl,
            string? forceMessage,
            string? optionalMessage,
            bool isActive)
        {
            minVersion = minVersion?.Trim() ?? string.Empty;
            latestVersion = latestVersion?.Trim() ?? string.Empty;
            storeUrl = storeUrl?.Trim() ?? string.Empty;
            forceMessage = forceMessage?.Trim() ?? string.Empty;
            optionalMessage = optionalMessage?.Trim() ?? string.Empty;

            if (!AppUpdateRules.IsValidVersion(minVersion))
                throw new DomainException("MinVersion 'x.y.z' biçiminde olmalıdır (örnek: 2.0.0).");

            if (!AppUpdateRules.IsValidVersion(latestVersion))
                throw new DomainException("LatestVersion 'x.y.z' biçiminde olmalıdır (örnek: 2.1.0).");

            if (minVersion.Length > MaxVersionLength || latestVersion.Length > MaxVersionLength)
                throw new DomainException("Sürüm numarası 32 karakterden uzun olamaz.");

            if (AppUpdateRules.CompareVersions(minVersion, latestVersion) > 0)
                throw new DomainException("MinVersion, LatestVersion değerinden büyük olamaz.");

            if (string.IsNullOrWhiteSpace(storeUrl))
                throw new DomainException("Mağaza bağlantısı (StoreUrl) zorunludur.");

            if (storeUrl.Length > MaxStoreUrlLength)
                throw new DomainException("Mağaza bağlantısı 500 karakterden uzun olamaz.");

            if (!Uri.TryCreate(storeUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new DomainException("Mağaza bağlantısı geçerli bir http/https adresi olmalıdır.");
            }

            if (forceMessage.Length > MaxMessageLength)
                throw new DomainException("Zorunlu güncelleme mesajı 1000 karakterden uzun olamaz.");

            if (optionalMessage.Length > MaxMessageLength)
                throw new DomainException("İsteğe bağlı güncelleme mesajı 1000 karakterden uzun olamaz.");

            MinVersion = minVersion;
            LatestVersion = latestVersion;
            StoreUrl = storeUrl;
            ForceMessage = forceMessage;
            OptionalMessage = optionalMessage;
            IsActive = isActive;
            UpdatedAt = DateTime.UtcNow;
        }
    }
}
