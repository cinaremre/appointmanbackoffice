using Rezervise.Domain.Common;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Bir abonelik planının belirli bir faturalandırma dönemi için fiyatı ve
    /// geçerlilik aralığı. Fiyat geçmişi silinmez; yeni fiyat yeni satır olarak
    /// eklenir. Aynı plan + dönem için aralıklar çakışamaz; kontrol
    /// <c>ISubscriptionPricingService</c> tarafından yapılır ve veritabanında
    /// (PlanId, BillingPeriod, ValidFrom) benzersizdir.
    /// </summary>
    public class SubscriptionPlanPrice : BaseEntity
    {
        public Guid PlanId { get; private set; }
        public EnumBillingPeriod BillingPeriod { get; private set; }

        /// <summary>KDV hariç tutar.</summary>
        public decimal NetAmount { get; private set; }

        /// <summary>KDV oranı (%).</summary>
        public decimal VatRate { get; private set; }

        /// <summary>KDV dahil tutar.</summary>
        public decimal GrossAmount { get; private set; }

        public string Currency { get; private set; }

        /// <summary>UTC geçerlilik başlangıcı (dahil).</summary>
        public DateTime ValidFrom { get; private set; }

        /// <summary>UTC geçerlilik sonu (hariç); null = süresiz.</summary>
        public DateTime? ValidTo { get; private set; }

        public bool IsActive { get; private set; }

        private SubscriptionPlanPrice() { } // EF Core

        public SubscriptionPlanPrice(
            Guid planId,
            EnumBillingPeriod billingPeriod,
            decimal netAmount,
            decimal vatRate,
            DateTime validFrom,
            DateTime? validTo = null,
            string currency = Money.DefaultCurrency)
            : this(Guid.NewGuid(), planId, billingPeriod, netAmount, vatRate, validFrom, validTo, currency)
        {
        }

        public SubscriptionPlanPrice(
            Guid id,
            Guid planId,
            EnumBillingPeriod billingPeriod,
            decimal netAmount,
            decimal vatRate,
            DateTime validFrom,
            DateTime? validTo = null,
            string currency = Money.DefaultCurrency)
            : base(id)
        {
            if (planId == Guid.Empty)
                throw new ArgumentException("Plan ID boş olamaz.", nameof(planId));

            PlanId = planId;
            BillingPeriod = billingPeriod;
            SetAmounts(netAmount, vatRate);
            SetValidity(validFrom, validTo);
            SetCurrency(currency);
            IsActive = true;
        }

        /// <summary>KDV hariç tutarı ve oranı günceller; KDV dahil tutarı yeniden hesaplar.</summary>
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

        /// <summary>KDV dahil tutar ve orandan net tutarı türetir.</summary>
        public void SetAmountsFromGross(decimal grossAmount, decimal vatRate)
        {
            if (grossAmount < 0)
                throw new DomainException("Fiyat negatif olamaz.");

            if (vatRate < 0 || vatRate > 100)
                throw new DomainException("KDV oranı 0-100 arasında olmalıdır.");

            GrossAmount = Money.Round(grossAmount);
            VatRate = vatRate;
            NetAmount = Money.NetFromGross(GrossAmount, vatRate);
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

        /// <summary>Verilen UTC anda fiyat geçerli mi? [ValidFrom, ValidTo)</summary>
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
