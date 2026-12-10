using System.ComponentModel.DataAnnotations;

namespace Rezervise.BackOffice.Api.Configuration
{
    /// <summary>
    /// Backoffice hız sınırı ayarları. Giriş uçları genel trafikten daha sıkı
    /// sınırlanır; böylece parola deneme saldırıları yavaşlatılır.
    /// </summary>
    public sealed class BackOfficeRateLimitingSettings
    {
        /// <summary>Yapılandırma bölümü adı.</summary>
        public const string SectionName = "RateLimiting";

        /// <summary>Tüm uçlar için istemci başına pencere içi istek sınırı.</summary>
        [Range(1, 10000)]
        public int GlobalPermitLimit { get; init; } = 120;

        /// <summary>Genel sınırın pencere uzunluğu (saniye).</summary>
        [Range(1, 3600)]
        public int GlobalWindowSeconds { get; init; } = 60;

        /// <summary>Giriş uçları için istemci başına pencere içi istek sınırı.</summary>
        [Range(1, 100)]
        public int AuthPermitLimit { get; init; } = 5;

        /// <summary>Giriş sınırının pencere uzunluğu (saniye).</summary>
        [Range(1, 3600)]
        public int AuthWindowSeconds { get; init; } = 60;
    }
}
