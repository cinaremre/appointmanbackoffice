using Rezervise.Domain.Common;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// İşletmenin satın aldığı eklenti (add-on) aboneliği. Satın alma anındaki
    /// fiyat snapshot'ı saklanır; dönem sonunda iptal edilir veya plan kapsamına
    /// girerse faturalanmadan CoveredByPlan durumuna geçer.
    /// </summary>
    public class BusinessFeatureAddOn : BaseEntity
    {
        public Guid BusinessId { get; private set; }
        public Guid FeatureId { get; private set; }
        public Guid FeaturePriceId { get; private set; }
        public EnumBillingPeriod BillingPeriod { get; private set; }
        public int Quantity { get; private set; }

        // Fiyat snapshot'ı (birim başına)
        public decimal UnitNetAmount { get; private set; }
        public decimal VatRate { get; private set; }
        public decimal UnitGrossAmount { get; private set; }
        public string Currency { get; private set; }

        public DateTime StartsAt { get; private set; }
        public DateTime? EndsAt { get; private set; }
        public DateTime? CancelledAt { get; private set; }
        public bool CancelAtPeriodEnd { get; private set; }
        public BusinessFeatureAddOnStatus Status { get; private set; }
        public Guid PurchasedBy { get; private set; }

        public FeatureDefinition Feature { get; private set; }
        public FeaturePrice FeaturePrice { get; private set; }

        private BusinessFeatureAddOn() { } // EF Core

        public BusinessFeatureAddOn(
            Guid businessId,
            Guid featureId,
            Guid featurePriceId,
            EnumBillingPeriod billingPeriod,
            int quantity,
            decimal unitNetAmount,
            decimal vatRate,
            decimal unitGrossAmount,
            string currency,
            DateTime startsAt,
            DateTime? endsAt,
            Guid purchasedBy,
            BusinessFeatureAddOnStatus status = BusinessFeatureAddOnStatus.Active)
            : this(Guid.NewGuid(), businessId, featureId, featurePriceId, billingPeriod, quantity,
                  unitNetAmount, vatRate, unitGrossAmount, currency, startsAt, endsAt, purchasedBy, status)
        {
        }

        public BusinessFeatureAddOn(
            Guid id,
            Guid businessId,
            Guid featureId,
            Guid featurePriceId,
            EnumBillingPeriod billingPeriod,
            int quantity,
            decimal unitNetAmount,
            decimal vatRate,
            decimal unitGrossAmount,
            string currency,
            DateTime startsAt,
            DateTime? endsAt,
            Guid purchasedBy,
            BusinessFeatureAddOnStatus status = BusinessFeatureAddOnStatus.Active)
            : base(id)
        {
            if (businessId == Guid.Empty)
                throw new ArgumentException("İşletme ID boş olamaz.", nameof(businessId));

            if (featureId == Guid.Empty)
                throw new ArgumentException("Özellik ID boş olamaz.", nameof(featureId));

            if (featurePriceId == Guid.Empty)
                throw new ArgumentException("Fiyat ID boş olamaz.", nameof(featurePriceId));

            if (purchasedBy == Guid.Empty)
                throw new ArgumentException("Satın alan kullanıcı ID boş olamaz.", nameof(purchasedBy));

            if (quantity < 1)
                throw new DomainException("Eklenti adedi en az 1 olmalıdır.");

            if (vatRate < 0 || vatRate > 100)
                throw new DomainException("KDV oranı 0-100 arasında olmalıdır.");

            startsAt = DateTime.SpecifyKind(startsAt, DateTimeKind.Utc);

            if (endsAt.HasValue)
            {
                endsAt = DateTime.SpecifyKind(endsAt.Value, DateTimeKind.Utc);

                if (endsAt.Value <= startsAt)
                    throw new DomainException("Eklenti bitiş tarihi başlangıçtan sonra olmalıdır.");
            }

            BusinessId = businessId;
            FeatureId = featureId;
            FeaturePriceId = featurePriceId;
            BillingPeriod = billingPeriod;
            Quantity = quantity;
            UnitNetAmount = Money.Round(unitNetAmount);
            VatRate = vatRate;
            UnitGrossAmount = Money.Round(unitGrossAmount);
            Currency = NormalizeCurrency(currency);
            StartsAt = startsAt;
            EndsAt = endsAt;
            PurchasedBy = purchasedBy;
            Status = status;
        }

        public int? NextQuantity { get; private set; }

        public void ScheduleReduction(int quantity)
        {
            if (quantity < 1 || quantity > Quantity) throw new DomainException("Geçersiz dönem adedi.");
            NextQuantity = quantity == Quantity ? null : quantity;
        }

        public void ChangeQuantity(int quantity)
        {
            if (quantity < 1)
                throw new DomainException("Eklenti adedi en az 1 olmalıdır.");

            Quantity = quantity;
            NextQuantity = null;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Dönem yenilemede eklenti bitişini yeni abonelik dönem sonuna taşır.</summary>
        public void RenewPeriod(DateTime periodEnd)
        {
            if (Status != BusinessFeatureAddOnStatus.Active)
                return;

            periodEnd = DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc);

            if (periodEnd <= StartsAt)
                throw new DomainException("Eklenti dönem sonu başlangıçtan sonra olmalıdır.");

            if (NextQuantity is int next) ChangeQuantity(next);
            EndsAt = periodEnd;
            UpdatedAt = DateTime.UtcNow;
        }

        public void ScheduleCancel(DateTime cancelledAt, DateTime effectiveAt)
        {
            if (Status is BusinessFeatureAddOnStatus.Cancelled or BusinessFeatureAddOnStatus.Expired)
                throw new DomainException("Eklenti zaten iptal edilmiş.");

            if (CancelAtPeriodEnd)
                throw new DomainException("Eklenti için iptal zaten planlandı.");

            cancelledAt = DateTime.SpecifyKind(cancelledAt, DateTimeKind.Utc);
            effectiveAt = DateTime.SpecifyKind(effectiveAt, DateTimeKind.Utc);

            if (effectiveAt <= cancelledAt)
                throw new DomainException("İptal yürürlük tarihi iptal anından sonra olmalı.");

            CancelAtPeriodEnd = true;
            CancelledAt = cancelledAt;
            EndsAt = effectiveAt;
            UpdatedAt = DateTime.UtcNow;
        }

        public void CancelScheduled()
        {
            if (!CancelAtPeriodEnd)
                return;

            CancelAtPeriodEnd = false;
            CancelledAt = null;
            UpdatedAt = DateTime.UtcNow;
        }

        public void CancelImmediately(DateTime at)
        {
            at = DateTime.SpecifyKind(at, DateTimeKind.Utc);
            CancelAtPeriodEnd = true;
            CancelledAt ??= at;
            EndsAt = at;
            Status = BusinessFeatureAddOnStatus.Cancelled;
            UpdatedAt = DateTime.UtcNow;
        }

        public void MarkCoveredByPlan(DateTime at)
        {
            if (Status is BusinessFeatureAddOnStatus.Expired or BusinessFeatureAddOnStatus.Cancelled)
                return;

            Status = BusinessFeatureAddOnStatus.CoveredByPlan;
            UpdatedAt = DateTime.SpecifyKind(at, DateTimeKind.Utc);
        }

        public void Reactivate(DateTime at)
        {
            if (Status != BusinessFeatureAddOnStatus.CoveredByPlan)
                return;

            Status = BusinessFeatureAddOnStatus.Active;
            EndsAt = CancelAtPeriodEnd ? EndsAt : null;
            UpdatedAt = DateTime.SpecifyKind(at, DateTimeKind.Utc);
        }

        public void Expire(DateTime at)
        {
            if (Status == BusinessFeatureAddOnStatus.Expired)
                return;

            Status = BusinessFeatureAddOnStatus.Expired;
            EndsAt ??= DateTime.SpecifyKind(at, DateTimeKind.Utc);
            UpdatedAt = DateTime.SpecifyKind(at, DateTimeKind.Utc);
        }

        public void MarkCancelledByPlanCoverage()
        {
            // Plan kapsamına giren add-on faturalanmaz; dönem sonunda yenilenmez.
            CancelAtPeriodEnd = true;
            UpdatedAt = DateTime.UtcNow;
        }

        private static string NormalizeCurrency(string currency)
        {
            if (string.IsNullOrWhiteSpace(currency))
                throw new DomainException("Para birimi boş olamaz.");

            currency = currency.Trim().ToUpperInvariant();

            if (currency.Length != 3)
                throw new DomainException("Para birimi 3 harfli ISO kodu olmalı.");

            return currency;
        }
    }
}
