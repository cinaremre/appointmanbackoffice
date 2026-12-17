using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Platformda tanımlı bir ücretli/entitlement özelliği (Modül 14).
    /// Kodu benzersizdir; plan ve override kayıtları bu tanıma bağlanır.
    /// </summary>
    public class FeatureDefinition : BaseEntity
    {
        public string Code { get; private set; }
        public string Name { get; private set; }
        public string? Description { get; private set; }

        /// <summary>Core = zorunlu/ücretsiz, AddOn = ücretli eklenti.</summary>
        public FeatureKind Kind { get; private set; }

        /// <summary>Kota ölçü birimi (mesaj, rezervasyon, personel...).</summary>
        public FeatureUnit Unit { get; private set; }

        /// <summary>İşletme bu özelliği operasyonel olarak aç/kapatabilir mi?</summary>
        public bool IsConfigurable { get; private set; }

        /// <summary>Eklenti/özellik için varsayılan dönemsel kota; null = sınırsız.</summary>
        public int? DefaultQuota { get; private set; }

        public int SortOrder { get; private set; }
        public string? Icon { get; private set; }

        /// <summary>Katalog grubu (Randevu, İletişim, Analitik, Operasyon, Finans).</summary>
        public string? GroupName { get; private set; }

        /// <summary>Devre dışı özellik hiçbir kaynaktan açık dönmez (global kill switch).</summary>
        public bool IsActive { get; private set; }

        private FeatureDefinition() { } // EF Core

        public FeatureDefinition(
            string code,
            string name,
            string? description = null,
            FeatureKind kind = FeatureKind.AddOn,
            FeatureUnit unit = FeatureUnit.None,
            bool isConfigurable = true,
            int? defaultQuota = null,
            int sortOrder = 0,
            string? icon = null,
            string? groupName = null)
            : this(Guid.NewGuid(), code, name, description, kind, unit, isConfigurable,
                  defaultQuota, sortOrder, icon, groupName)
        {
        }

        public FeatureDefinition(
            Guid id,
            string code,
            string name,
            string? description = null,
            FeatureKind kind = FeatureKind.AddOn,
            FeatureUnit unit = FeatureUnit.None,
            bool isConfigurable = true,
            int? defaultQuota = null,
            int sortOrder = 0,
            string? icon = null,
            string? groupName = null)
            : base(id)
        {
            SetCode(code);
            SetName(name);
            SetDescription(description);
            SetClassification(kind, unit, isConfigurable, defaultQuota, sortOrder, icon, groupName);
            IsActive = true;
        }

        public void SetCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                throw new DomainException("Özellik kodu boş olamaz.");

            code = code.Trim();

            if (code.Length < 2 || code.Length > 64)
                throw new DomainException("Özellik kodu 2-64 karakter arasında olmalı.");

            Code = code;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new DomainException("Özellik adı boş olamaz.");

            if (name.Length < 2 || name.Length > 100)
                throw new DomainException("Özellik adı 2-100 karakter arasında olmalı.");

            Name = name;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetDescription(string? description)
        {
            if (description != null && description.Length > 500)
                throw new DomainException("Özellik açıklaması 500 karakterden uzun olamaz.");

            Description = description;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Sınıflandırma ve katalog alanlarını günceller. Core özellik
        /// işletme tarafından kapatılamaz; bu nedenle Core için IsConfigurable
        /// zorla false yapılır.
        /// </summary>
        public void SetClassification(
            FeatureKind kind,
            FeatureUnit unit,
            bool isConfigurable,
            int? defaultQuota,
            int sortOrder,
            string? icon,
            string? groupName)
        {
            if (defaultQuota.HasValue && defaultQuota.Value < 0)
                throw new DomainException("Varsayılan kota negatif olamaz.");

            if (icon != null && icon.Length > 100)
                throw new DomainException("İkon adı 100 karakterden uzun olamaz.");

            if (groupName != null && groupName.Length > 50)
                throw new DomainException("Grup adı 50 karakterden uzun olamaz.");

            Kind = kind;
            Unit = unit;
            IsConfigurable = kind == FeatureKind.Core ? false : isConfigurable;
            DefaultQuota = defaultQuota;
            SortOrder = sortOrder;
            Icon = icon;
            GroupName = groupName;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Activate()
        {
            if (IsActive)
                return;

            IsActive = true;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Deactivate()
        {
            if (!IsActive)
                return;

            IsActive = false;
            UpdatedAt = DateTime.UtcNow;
        }
    }
}
