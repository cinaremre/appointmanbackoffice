using Rezervise.Domain.Common;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Abonelik ödemesini oluşturan tek kalem (plan, add-on, orantılı
    /// fiyat farkı veya indirim). Toplamlar kalemlerin KDV dahil toplamıdır.
    /// </summary>
    public class SubscriptionPaymentLine : BaseEntity
    {
        public Guid PaymentId { get; private set; }
        public SubscriptionPaymentLineType LineType { get; private set; }
        public Guid? FeatureId { get; private set; }
        public Guid? BusinessFeatureAddOnId { get; private set; }
        public string Description { get; private set; }
        public int Quantity { get; private set; }
        public decimal UnitNetAmount { get; private set; }
        public decimal NetAmount { get; private set; }
        public decimal VatRate { get; private set; }
        public decimal VatAmount { get; private set; }
        public decimal GrossAmount { get; private set; }

        public SubscriptionPayment Payment { get; private set; }

        private SubscriptionPaymentLine() { } // EF Core

        public SubscriptionPaymentLine(
            Guid paymentId,
            SubscriptionPaymentLineType lineType,
            string description,
            int quantity,
            decimal unitNetAmount,
            decimal vatRate,
            Guid? featureId = null,
            Guid? businessFeatureAddOnId = null)
            : this(Guid.NewGuid(), paymentId, lineType, description, quantity, unitNetAmount, vatRate, featureId, businessFeatureAddOnId)
        {
        }

        public SubscriptionPaymentLine(
            Guid id,
            Guid paymentId,
            SubscriptionPaymentLineType lineType,
            string description,
            int quantity,
            decimal unitNetAmount,
            decimal vatRate,
            Guid? featureId = null,
            Guid? businessFeatureAddOnId = null)
            : base(id)
        {
            if (paymentId == Guid.Empty)
                throw new ArgumentException("Ödeme ID boş olamaz.", nameof(paymentId));

            if (string.IsNullOrWhiteSpace(description))
                throw new DomainException("Kalem açıklaması boş olamaz.");

            if (description.Length > 200)
                throw new DomainException("Kalem açıklaması 200 karakterden uzun olamaz.");

            if (quantity < 1)
                throw new DomainException("Kalem adedi en az 1 olmalıdır.");

            // İndirim/orantılı iade kalemleri negatif olabilir; Plan/AddOn kalemleri negatif olamaz.
            if (unitNetAmount < 0
                && lineType is not (SubscriptionPaymentLineType.Discount
                    or SubscriptionPaymentLineType.Proration))
                throw new DomainException("Birim fiyat negatif olamaz.");

            if (vatRate < 0 || vatRate > 100)
                throw new DomainException("KDV oranı 0-100 arasında olmalıdır.");

            PaymentId = paymentId;
            LineType = lineType;
            FeatureId = featureId;
            BusinessFeatureAddOnId = businessFeatureAddOnId;
            Description = description.Trim();
            Quantity = quantity;
            UnitNetAmount = Money.Round(unitNetAmount);
            NetAmount = Money.Round(UnitNetAmount * quantity);
            VatRate = vatRate;
            VatAmount = Money.VatFromNet(NetAmount, vatRate);
            GrossAmount = Money.Round(NetAmount + VatAmount);
        }
    }
}
