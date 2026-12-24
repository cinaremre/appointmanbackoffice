namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// BackOffice API'sine istek gönderebilen istemci (ör. "backoffice", "web").
    /// Anahtarın kendisi saklanmaz; yalnızca SHA-256 özeti tutulur. Gelen her
    /// <c>X-Api-Key</c> başlığı özetlenip bu kayıtla eşleştirilir.
    /// </summary>
    public class ApiClient : BaseEntity
    {
        public const int MaxNameLength = 50;

        /// <summary>İstemci adı (benzersiz), ör. "backoffice" veya "web".</summary>
        public string Name { get; private set; } = string.Empty;

        /// <summary>API anahtarının küçük harfli hex SHA-256 özeti (64 karakter).</summary>
        public string KeyHash { get; private set; } = string.Empty;

        /// <summary>Pasifse anahtar reddedilir (anahtar iptali).</summary>
        public bool IsActive { get; private set; }

        public DateTime? LastUsedAtUtc { get; private set; }

        private ApiClient() { }

        public ApiClient(string name, string keyHash, DateTime nowUtc)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength)
                throw new ArgumentException("İstemci adı geçersiz.", nameof(name));

            if (string.IsNullOrWhiteSpace(keyHash) || keyHash.Length != 64)
                throw new ArgumentException("Anahtar özeti geçersiz.", nameof(keyHash));

            Name = name.Trim().ToLowerInvariant();
            KeyHash = keyHash.ToLowerInvariant();
            IsActive = true;
            CreatedAt = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        }

        public void Deactivate()
        {
            if (!IsActive)
                return;

            IsActive = false;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Touch(DateTime nowUtc)
        {
            LastUsedAtUtc = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        }
    }
}
