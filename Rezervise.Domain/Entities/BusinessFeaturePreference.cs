using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// İşletmenin opsiyonel bir özelliği aç/kapat tercihi. Erişim hakkını
    /// değiştirmez, yalnızca operasyonel olarak susturur; faturalama devam eder.
    /// Core özellikler için kapatma kaydı tutulamaz.
    /// </summary>
    public class BusinessFeaturePreference : BaseEntity
    {
        public Guid BusinessId { get; private set; }
        public Guid FeatureId { get; private set; }
        public bool IsEnabled { get; private set; }
        public Guid UpdatedBy { get; private set; }

        public FeatureDefinition Feature { get; private set; }

        private BusinessFeaturePreference() { } // EF Core

        public BusinessFeaturePreference(
            Guid businessId,
            Guid featureId,
            bool isEnabled,
            Guid updatedBy,
            FeatureKind featureKind = FeatureKind.AddOn)
            : base(Guid.NewGuid())
        {
            if (businessId == Guid.Empty)
                throw new ArgumentException("İşletme ID boş olamaz.", nameof(businessId));

            if (featureId == Guid.Empty)
                throw new ArgumentException("Özellik ID boş olamaz.", nameof(featureId));

            if (updatedBy == Guid.Empty)
                throw new ArgumentException("Güncelleyen kullanıcı ID boş olamaz.", nameof(updatedBy));

            if (featureKind == FeatureKind.Core && !isEnabled)
                throw new DomainException("Zorunlu (core) özellik kapatılamaz.");

            BusinessId = businessId;
            FeatureId = featureId;
            IsEnabled = isEnabled;
            UpdatedBy = updatedBy;
        }

        public void Set(bool isEnabled, FeatureKind featureKind, Guid updatedBy)
        {
            if (updatedBy == Guid.Empty)
                throw new ArgumentException("Güncelleyen kullanıcı ID boş olamaz.", nameof(updatedBy));

            if (featureKind == FeatureKind.Core && !isEnabled)
                throw new DomainException("Zorunlu (core) özellik kapatılamaz.");

            IsEnabled = isEnabled;
            UpdatedBy = updatedBy;
            UpdatedAt = DateTime.UtcNow;
        }
    }
}
