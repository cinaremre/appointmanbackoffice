using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// İşletme sahibinin otomatik ödeme talimatı. Sağlayıcı merchant
    /// bilgileri tanımlı değilse talimat yerelde <see cref="EnumMandateStatus.PendingProviderSetup"/>
    /// durumunda tutulur; sağlayıcı bağlandığında etkinleştirilir.
    /// </summary>
    public class AutoPaymentMandate : BaseEntity
    {
        public Guid BusinessId { get; private set; }
        public Guid? SubscriptionId { get; private set; }
        public string Provider { get; private set; }
        public EnumMandateStatus Status { get; private set; }
        public string? ProviderReference { get; private set; }
        public Guid CreatedByUserId { get; private set; }
        public Guid? CancelledByUserId { get; private set; }
        public DateTime? CancelledAt { get; private set; }
        public DateTime? LastChargedAt { get; private set; }

        private AutoPaymentMandate() { } // EF Core

        public AutoPaymentMandate(
            Guid businessId,
            Guid? subscriptionId,
            string provider,
            EnumMandateStatus status,
            Guid createdByUserId,
            string? providerReference = null)
            : this(Guid.NewGuid(), businessId, subscriptionId, provider, status, createdByUserId, providerReference)
        {
        }

        public AutoPaymentMandate(
            Guid id,
            Guid businessId,
            Guid? subscriptionId,
            string provider,
            EnumMandateStatus status,
            Guid createdByUserId,
            string? providerReference = null)
            : base(id)
        {
            if (businessId == Guid.Empty)
                throw new ArgumentException("İşletme ID boş olamaz.", nameof(businessId));

            if (createdByUserId == Guid.Empty)
                throw new ArgumentException("Oluşturan kullanıcı ID boş olamaz.", nameof(createdByUserId));

            if (string.IsNullOrWhiteSpace(provider))
                throw new DomainException("Ödeme sağlayıcısı boş olamaz.");

            BusinessId = businessId;
            SubscriptionId = subscriptionId;
            Provider = provider.Trim();
            Status = status;
            CreatedByUserId = createdByUserId;
            ProviderReference = providerReference;
        }

        public void Activate(string? providerReference)
        {
            Status = EnumMandateStatus.Active;
            ProviderReference = providerReference;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Cancel(Guid cancelledByUserId, DateTime cancelledAt)
        {
            if (Status == EnumMandateStatus.Cancelled)
                return;

            Status = EnumMandateStatus.Cancelled;
            CancelledByUserId = cancelledByUserId;
            CancelledAt = DateTime.SpecifyKind(cancelledAt, DateTimeKind.Utc);
            UpdatedAt = DateTime.UtcNow;
        }

        public void MarkFailed()
        {
            Status = EnumMandateStatus.Failed;
            UpdatedAt = DateTime.UtcNow;
        }

        public void RecordCharge(DateTime chargedAt)
        {
            LastChargedAt = DateTime.SpecifyKind(chargedAt, DateTimeKind.Utc);
            UpdatedAt = DateTime.UtcNow;
        }
    }
}
