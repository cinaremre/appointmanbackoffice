using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Anahtar/değer tabanlı sistem ayarı. Abonelik modülünde örneğin
    /// varsayılan trial gün sayısı (<c>Subscription.DefaultTrialDays</c>)
    /// buradan okunur. Değerler metin olarak saklanır; tip dönüşümü
    /// uygulama katmanındaki servis tarafından yapılır.
    /// </summary>
    public class SystemSetting : BaseEntity
    {
        public string Key { get; private set; }
        public string Value { get; private set; }
        public string? Description { get; private set; }

        private SystemSetting() { } // EF Core

        public SystemSetting(string key, string value, string? description = null)
            : this(Guid.NewGuid(), key, value, description)
        {
        }

        public SystemSetting(Guid id, string key, string value, string? description = null)
            : base(id)
        {
            SetKey(key);
            SetValue(value);
            SetDescription(description);
        }

        public void SetKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new DomainException("Ayar anahtarı boş olamaz.");

            key = key.Trim();

            if (key.Length > 100)
                throw new DomainException("Ayar anahtarı 100 karakterden uzun olamaz.");

            Key = key;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetValue(string value)
        {
            if (value is null)
                throw new DomainException("Ayar değeri boş olamaz.");

            if (value.Length > 500)
                throw new DomainException("Ayar değeri 500 karakterden uzun olamaz.");

            Value = value;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetDescription(string? description)
        {
            if (description is not null && description.Length > 500)
                throw new DomainException("Ayar açıklaması 500 karakterden uzun olamaz.");

            Description = description;
            UpdatedAt = DateTime.UtcNow;
        }
    }
}
