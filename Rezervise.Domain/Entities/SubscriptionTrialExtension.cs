using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Trial süresinin yönetici tarafından uzatılmasının değiştirilemez
    /// denetim izi. Her uzatma yeni satır üretir; silme/güncelleme yoktur.
    /// Ayrıca <c>AdminAuditLog</c> kaydı yazılır.
    /// </summary>
    public class SubscriptionTrialExtension : BaseEntity
    {
        public Guid SubscriptionId { get; private set; }
        public Guid BusinessId { get; private set; }
        public DateTime PreviousTrialEndsAt { get; private set; }
        public DateTime NewTrialEndsAt { get; private set; }
        public int ExtendedDays { get; private set; }
        public string Reason { get; private set; }
        public Guid ExtendedByUserId { get; private set; }

        private SubscriptionTrialExtension() { } // EF Core

        public SubscriptionTrialExtension(
            Guid subscriptionId,
            Guid businessId,
            DateTime previousTrialEndsAt,
            DateTime newTrialEndsAt,
            int extendedDays,
            string reason,
            Guid extendedByUserId)
            : this(Guid.NewGuid(), subscriptionId, businessId, previousTrialEndsAt,
                  newTrialEndsAt, extendedDays, reason, extendedByUserId)
        {
        }

        public SubscriptionTrialExtension(
            Guid id,
            Guid subscriptionId,
            Guid businessId,
            DateTime previousTrialEndsAt,
            DateTime newTrialEndsAt,
            int extendedDays,
            string reason,
            Guid extendedByUserId)
            : base(id)
        {
            if (subscriptionId == Guid.Empty)
                throw new ArgumentException("Abonelik ID boş olamaz.", nameof(subscriptionId));

            if (businessId == Guid.Empty)
                throw new ArgumentException("İşletme ID boş olamaz.", nameof(businessId));

            if (extendedDays <= 0)
                throw new DomainException("Uzatma gün sayısı sıfırdan büyük olmalıdır.");

            if (string.IsNullOrWhiteSpace(reason))
                throw new DomainException("Trial uzatma gerekçesi zorunludur.");

            if (reason.Length > 1000)
                throw new DomainException("Trial uzatma gerekçesi 1000 karakterden uzun olamaz.");

            if (extendedByUserId == Guid.Empty)
                throw new ArgumentException("Uzatmayı yapan kullanıcı ID boş olamaz.", nameof(extendedByUserId));

            previousTrialEndsAt = DateTime.SpecifyKind(previousTrialEndsAt, DateTimeKind.Utc);
            newTrialEndsAt = DateTime.SpecifyKind(newTrialEndsAt, DateTimeKind.Utc);

            if (newTrialEndsAt <= previousTrialEndsAt)
                throw new DomainException("Yeni trial bitişi öncekinden sonra olmalıdır.");

            SubscriptionId = subscriptionId;
            BusinessId = businessId;
            PreviousTrialEndsAt = previousTrialEndsAt;
            NewTrialEndsAt = newTrialEndsAt;
            ExtendedDays = extendedDays;
            Reason = reason.Trim();
            ExtendedByUserId = extendedByUserId;
        }
    }
}
