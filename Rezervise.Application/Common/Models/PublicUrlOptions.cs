using Microsoft.Extensions.Configuration;

namespace Rezervise.Application.Common.Models
{
    /// <summary>
    /// Public işletme adreslerinin (slug tabanlı URL) kök adresi.
    /// "PublicUrl" yapılandırma bölümünden okunur; domain hardcoded değildir.
    /// </summary>
    public sealed class PublicUrlOptions
    {
        /// <summary>Yapılandırma bölüm adı.</summary>
        public const string SectionName = "PublicUrl";

        /// <summary>Varsayılan public site kökü.</summary>
        public const string DefaultBaseUrl = "https://rezervise.com";

        /// <summary>
        /// Public web sitesinin kök adresi (sonunda eğik çizgi olmadan).
        /// Örn. "https://rezervise.com".
        /// </summary>
        public string BaseUrl { get; set; } = DefaultBaseUrl;

        /// <summary>
        /// Yapılandırmadan public URL ayarlarını okur. Boş veya hatalı değerde
        /// varsayılan kök adrese düşer; uygulamayı durdurmaz.
        /// </summary>
        public static PublicUrlOptions FromConfiguration(IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(configuration);

            var configured = configuration[$"{SectionName}:BaseUrl"];
            var baseUrl = string.IsNullOrWhiteSpace(configured)
                ? DefaultBaseUrl
                : configured.Trim();

            return new PublicUrlOptions
            {
                BaseUrl = baseUrl.TrimEnd('/')
            };
        }

        /// <summary>Slug için tam public URL üretir.</summary>
        public string BuildUrl(string? slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return string.Empty;

            var root = string.IsNullOrWhiteSpace(BaseUrl) ? DefaultBaseUrl : BaseUrl.TrimEnd('/');
            return $"{root}/{slug.Trim().Trim('/')}";
        }
    }
}
