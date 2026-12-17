using Rezervise.Domain.Common;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Eklenti (add-on) fiyat geçmişi. SubscriptionPlanPrice deseniyle aynıdır;
    /// fiyat geçmişi silinmez, yeni fiyat yeni satır olarak eklenir.
    /// </summary>
    public class FeaturePrice : BaseEntity
    {
        public Guid FeatureId { get; private set; }
        public EnumBillingPeriod BillingPeriod { get; private set; }
        public decimal NetAmount { get; private set; }
        public decimal VatRate { get; private set; }
        public decimal GrossAmount { get; private set; }
        public string Currency { get; private set; }
        public DateTime ValidFrom { get; private set; }
        public DateTime? ValidTo { get; private set; }
        public bool IsActive { get; private set; }

        public FeatureDefinition Feature { get; private set; }

        private FeaturePrice() { } // EF Core

        public FeaturePrice(
            Guid featureId,
            EnumBillingPeriod billingPeriod,
            decimal netAmount,
            decimal vatRate,
            DateTime validFrom,
            DateTime? validTo = null,
            string currency = Money.DefaultCurrency)
            : this(Guid.NewGuid(), featureId, billingPeriod, netAmount, vatRate, validFrom, validTo, currency)
        {
        }

        public FeaturePrice(
            Guid id,
            Guid featureId,
            EnumBillingPeriod billingPeriod,
            decimal netAmount,
            decimal vatRate,
            DateTime validFrom,
            DateTime? validTo = null,
            string currency = Money.DefaultCurrency)
            : base(id)
        {
            if (featureId == Guid.Empty)
                throw new ArgumentException("Özellik ID boş olamaz.", nameof(featureId));

            FeatureId = featureId;
            BillingPeriod = billingPeriod;
            SetAmounts(netAmount, vatRate);
            SetValidity(validFrom, validTo);
            SetCurrency(currency);
            IsActive = true;
        }

        public void SetAmounts(decimal netAmount, decimal vatRate)
        {
            if (netAmount < 0)
                throw new DomainException("Fiyat negatif olamaz.");

            if (vatRate < 0 || vatRate > 100)
                throw new DomainException("KDV oranı 0-100 arasında olmalıdır.");

            NetAmount = Money.Round(netAmount);
            VatRate = vatRate;
            GrossAmount = Money.GrossFromNet(NetAmount, vatRate);
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetValidity(DateTime validFrom, DateTime? validTo)
        {
            validFrom = DateTime.SpecifyKind(validFrom, DateTimeKind.Utc);

            if (validTo.HasValue)
            {
                validTo = DateTime.SpecifyKind(validTo.Value, DateTimeKind.Utc);

                if (validTo.Value <= validFrom)
                    throw new DomainException("Fiyat geçerlilik sonu başlangıçtan sonra olmalıdır.");
            }

            ValidFrom = validFrom;
            ValidTo = validTo;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetCurrency(string currency)
        {
            if (string.IsNullOrWhiteSpace(currency))
                throw new DomainException("Para birimi boş olamaz.");

            currency = currency.Trim().ToUpperInvariant();

            if (currency.Length != 3)
                throw new DomainException("Para birimi 3 harfli ISO kodu olmalı.");

            Currency = currency;
            UpdatedAt = DateTime.UtcNow;
        }

        public bool IsValidAt(DateTime utc)
            => IsActive
               && ValidFrom <= utc
               && (ValidTo is null || utc < ValidTo.Value);

        public void Deactivate()
        {
            if (!IsActive)
                return;

            IsActive = false;
            UpdatedAt = DateTime.UtcNow;
        }
    }
}
