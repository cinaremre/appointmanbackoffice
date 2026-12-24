using System.Security.Cryptography;
using System.Text;

namespace Rezervise.Application.Common.Security
{
    /// <summary>
    /// BackOffice API istemci anahtarlarının üretimi ve özetlenmesi.
    /// Anahtarlar 256 bit rastgeledir; SHA-256 özeti yeterli ve tersine çevrilemezdir.
    /// </summary>
    public static class ApiKeyHasher
    {
        /// <summary>Yeni, kriptografik olarak rastgele bir API anahtarı üretir.</summary>
        /// <param name="prefix">Okunabilirlik için önek (ör. "rzv_bo_").</param>
        public static string Generate(string prefix)
        {
            var bytes = RandomNumberGenerator.GetBytes(32);
            var body = Convert.ToBase64String(bytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');

            return prefix + body;
        }

        /// <summary>Anahtarın küçük harfli hex SHA-256 özetini döndürür.</summary>
        public static string Hash(string apiKey)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

            var digest = SHA256.HashData(Encoding.UTF8.GetBytes(apiKey.Trim()));
            return Convert.ToHexString(digest).ToLowerInvariant();
        }
    }
}
