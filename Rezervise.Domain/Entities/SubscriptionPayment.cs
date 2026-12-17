using Rezervise.Domain.Common;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Abonelik ödemesi. Aynı kayıt hem ödeme geçmişini hem de "ödemesi
    /// alınmış, faturası kesilecek" kuyruğunu besler. İadeler pozitif
    /// tutarlı ters kayıt olarak tutulur; <see cref="IsRefund"/> ve
    /// <see cref="RefersToPaymentId"/> ile orijinal ödemeye bağlanır.
    /// </summary>
    public class SubscriptionPayment : BaseEntity
    {
        public Guid BusinessId { get; private set; }
        public Guid SubscriptionId { get; private set; }
        public Guid? PlanPriceId { get; private set; }

        public decimal NetAmount { get; private set; }
        public decimal VatRate { get; private set; }
        public decimal VatAmount { get; private set; }
        public decimal GrossAmount { get; private set; }
        public string Currency { get; private set; }
        public EnumBillingPeriod BillingPeriod { get; private set; }

        public DateTime PeriodStart { get; private set; }
        public DateTime PeriodEnd { get; private set; }

        public EnumSubscriptionPaymentStatus Status { get; private set; }
        public string Provider { get; private set; }
        public string? ProviderTransactionId { get; private set; }
        public DateTime? PaidAt { get; private set; }
        public string? FailureReason { get; private set; }

        public bool IsRefund { get; private set; }
        public Guid? RefersToPaymentId { get; private set; }

        public EnumInvoiceStatus InvoiceStatus { get; private set; }
        public DateTime? InvoiceQueuedAt { get; private set; }
        public string? InvoiceNumber { get; private set; }
        public DateTime? InvoiceIssuedAt { get; private set; }

        private SubscriptionPayment() { } // EF Core

        public SubscriptionPayment(
            Guid businessId,
            Guid subscriptionId,
            Guid? planPriceId,
            decimal netAmount,
            decimal vatRate,
            decimal grossAmount,
            string currency,
            EnumBillingPeriod billingPeriod,
            DateTime periodStart,
            DateTime periodEnd,
            string provider)
            : this(Guid.NewGuid(), businessId, subscriptionId, planPriceId, netAmount, vatRate,
                  grossAmount, currency, billingPeriod, periodStart, periodEnd, provider)
        {
        }

        public SubscriptionPayment(
            Guid id,
            Guid businessId,
            Guid subscriptionId,
            Guid? planPriceId,
            decimal netAmount,
            decimal vatRate,
            decimal grossAmount,
            string currency,
            EnumBillingPeriod billingPeriod,
            DateTime periodStart,
            DateTime periodEnd,
            string provider)
            : base(id)
        {
            if (businessId == Guid.Empty)
                throw new ArgumentException("İşletme ID boş olamaz.", nameof(businessId));

            if (subscriptionId == Guid.Empty)
                throw new ArgumentException("Abonelik ID boş olamaz.", nameof(subscriptionId));

            if (netAmount < 0 || grossAmount < 0)
                throw new DomainException("Ödeme tutarı negatif olamaz.");

            if (vatRate < 0 || vatRate > 100)
                throw new DomainException("KDV oranı 0-100 arasında olmalıdır.");

            if (periodEnd <= periodStart)
                throw new DomainException("Ödeme dönemi bitişi başlangıçtan sonra olmalı.");

            if (string.IsNullOrWhiteSpace(provider))
                throw new DomainException("Ödeme sağlayıcısı boş olamaz.");

            BusinessId = businessId;
            SubscriptionId = subscriptionId;
            PlanPriceId = planPriceId;
            NetAmount = Money.Round(netAmount);
            VatRate = vatRate;
            GrossAmount = Money.Round(grossAmount);
            VatAmount = Money.Round(GrossAmount - NetAmount);
            SetCurrency(currency);
            BillingPeriod = billingPeriod;
            PeriodStart = DateTime.SpecifyKind(periodStart, DateTimeKind.Utc);
            PeriodEnd = DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc);
            Provider = provider.Trim();
            Status = EnumSubscriptionPaymentStatus.Pending;
            InvoiceStatus = EnumInvoiceStatus.NotRequired;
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

        /// <summary>Ödemeyi başarılı kabul eder ve fatura kuyruğuna alır.</summary>
        public void MarkPaid(string? providerTransactionId, DateTime paidAt)
        {
            if (Status == EnumSubscriptionPaymentStatus.Refunded)
                throw new DomainException("İade edilmiş ödeme tekrar ödenemez.");

            Status = EnumSubscriptionPaymentStatus.Paid;
            ProviderTransactionId = providerTransactionId;
            PaidAt = DateTime.SpecifyKind(paidAt, DateTimeKind.Utc);
            FailureReason = null;
            InvoiceStatus = EnumInvoiceStatus.Pending;
            UpdatedAt = DateTime.UtcNow;
        }

        public void MarkFailed(string? reason)
        {
            if (Status == EnumSubscriptionPaymentStatus.Paid)
                throw new DomainException("Ödenmiş kayıt başarısız yapılamaz.");

            Status = EnumSubscriptionPaymentStatus.Failed;
            FailureReason = reason;
            InvoiceStatus = EnumInvoiceStatus.NotRequired;
            UpdatedAt = DateTime.UtcNow;
        }

        public void QueueInvoice(DateTime queuedAt)
        {
            if (Status != EnumSubscriptionPaymentStatus.Paid)
                throw new DomainException("Yalnızca ödenmiş kayıt faturalandırma kuyruğuna alınabilir.");

            InvoiceStatus = EnumInvoiceStatus.Queued;
            InvoiceQueuedAt = DateTime.SpecifyKind(queuedAt, DateTimeKind.Utc);
            UpdatedAt = DateTime.UtcNow;
        }

        public void MarkInvoiced(string invoiceNumber, DateTime issuedAt)
        {
            if (string.IsNullOrWhiteSpace(invoiceNumber))
                throw new DomainException("Fatura numarası boş olamaz.");

            InvoiceStatus = EnumInvoiceStatus.Invoiced;
            InvoiceNumber = invoiceNumber.Trim();
            InvoiceIssuedAt = DateTime.SpecifyKind(issuedAt, DateTimeKind.Utc);
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Orijinal ödemeye bağlı iade (ters) kaydı üretir.</summary>
        public static SubscriptionPayment CreateRefund(
            SubscriptionPayment original,
            decimal refundAmount,
            DateTime refundedAt,
            decimal? lineVatRate = null)
        {
            if (original is null)
                throw new ArgumentNullException(nameof(original));

            if (original.IsRefund)
                throw new DomainException("İade kaydı tekrar iade edilemez.");

            if (original.Status != EnumSubscriptionPaymentStatus.Paid)
                throw new DomainException("Yalnızca ödenmiş kayıt iade edilebilir.");

            if (refundAmount <= 0)
                throw new DomainException("İade tutarı sıfırdan büyük olmalıdır.");

            if (refundAmount > original.GrossAmount)
                throw new DomainException("İade tutarı orijinal ödemeyi geçemez.");

            var vatRate = lineVatRate ?? original.VatRate;
            var refundNet = Money.NetFromGross(refundAmount, vatRate);

            var refund = new SubscriptionPayment(
                original.BusinessId,
                original.SubscriptionId,
                original.PlanPriceId,
                refundNet,
                vatRate,
                refundAmount,
                original.Currency,
                original.BillingPeriod,
                original.PeriodStart,
                original.PeriodEnd,
                original.Provider)
            {
                IsRefund = true,
                RefersToPaymentId = original.Id
            };

            refund.MarkPaid(null, refundedAt);
            refund.InvoiceStatus = EnumInvoiceStatus.NotRequired;

            if (refundAmount >= original.GrossAmount)
                original.Status = EnumSubscriptionPaymentStatus.Refunded;
            else
                original.Status = EnumSubscriptionPaymentStatus.PartiallyRefunded;

            original.UpdatedAt = DateTime.UtcNow;

            return refund;
        }
    }
}
