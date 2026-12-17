using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.DTOs
{
    /// <summary>Eklenti fiyat satırı (aylık/yıllık, KDV dahil/hariç).</summary>
    public class AddOnPriceDto
    {
        public Guid PriceId { get; init; }
        public EnumBillingPeriod BillingPeriod { get; init; }
        public decimal NetAmount { get; init; }
        public decimal VatRate { get; init; }
        public decimal VatAmount { get; init; }
        public decimal GrossAmount { get; init; }
        public string Currency { get; init; } = string.Empty;
        public DateTime ValidFrom { get; init; }
        public DateTime? ValidTo { get; init; }
    }

    /// <summary>İşletmenin satın aldığı eklenti kaydı.</summary>
    public class AddOnDto
    {
        public int? NextQuantity { get; init; }
        public Guid Id { get; init; }
        public Guid BusinessId { get; init; }
        public Guid FeatureId { get; init; }
        public string FeatureCode { get; init; } = string.Empty;
        public string FeatureName { get; init; } = string.Empty;
        public EnumBillingPeriod BillingPeriod { get; init; }
        public int Quantity { get; init; }
        public decimal UnitNetAmount { get; init; }
        public decimal VatRate { get; init; }
        public decimal UnitGrossAmount { get; init; }
        public decimal TotalNetAmount { get; init; }
        public decimal TotalVatAmount { get; init; }
        public decimal TotalGrossAmount { get; init; }
        public string Currency { get; init; } = string.Empty;
        public DateTime StartsAt { get; init; }
        public DateTime? EndsAt { get; init; }
        public DateTime? CancelledAt { get; init; }
        public bool CancelAtPeriodEnd { get; init; }
        public BusinessFeatureAddOnStatus Status { get; init; }
        public Guid PurchasedBy { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>Eklenti mağazası katalog kartı.</summary>
    public class AddOnCatalogItemDto
    {
        public Guid FeatureId { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public FeatureUnit Unit { get; init; }
        public int? DefaultQuota { get; init; }
        public string? GroupName { get; init; }
        public AddOnPriceDto? MonthlyPrice { get; init; }
        public AddOnPriceDto? YearlyPrice { get; init; }
        public bool IncludedInPlan { get; init; }
        public bool Purchased { get; init; }
        public Guid? ActiveAddOnId { get; init; }
        public BusinessFeatureAddOnStatus? ActiveAddOnStatus { get; init; }
    }

    /// <summary>Eklenti satın alma sonucu.</summary>
    public class PurchaseFeatureAddOnResultDto
    {
        public AddOnDto AddOn { get; init; } = new();
        public SubscriptionPaymentDto? Payment { get; init; }
    }

    /// <summary>Eklenti iptal sonucu; admin anında iptalde iade ödemesi döner.</summary>
    public class CancelFeatureAddOnResultDto
    {
        public AddOnDto AddOn { get; init; } = new();
        public SubscriptionPaymentDto? RefundPayment { get; init; }
    }

    /// <summary>Abonelik özetindeki eklenti satırı.</summary>
    public class AddOnSummaryDto
    {
        public int? NextQuantity { get; init; }
        public Guid Id { get; init; }
        public string FeatureCode { get; init; } = string.Empty;
        public string FeatureName { get; init; } = string.Empty;
        public EnumBillingPeriod BillingPeriod { get; init; }
        public int Quantity { get; init; }
        public decimal UnitNetAmount { get; init; }
        public decimal VatRate { get; init; }
        public decimal TotalNetAmount { get; init; }
        public decimal TotalVatAmount { get; init; }
        public decimal TotalGrossAmount { get; init; }
        public string Currency { get; init; } = string.Empty;
        public DateTime StartsAt { get; init; }
        public DateTime? EndsAt { get; init; }
        public bool CancelAtPeriodEnd { get; init; }
        public BusinessFeatureAddOnStatus Status { get; init; }
    }

    /// <summary>Fatura/ödeme kalemi.</summary>
    public class SubscriptionPaymentLineDto
    {
        public Guid Id { get; init; }
        public Guid PaymentId { get; init; }
        public SubscriptionPaymentLineType LineType { get; init; }
        public Guid? FeatureId { get; init; }
        public Guid? BusinessFeatureAddOnId { get; init; }
        public string Description { get; init; } = string.Empty;
        public int Quantity { get; init; }
        public decimal UnitNetAmount { get; init; }
        public decimal NetAmount { get; init; }
        public decimal VatRate { get; init; }
        public decimal VatAmount { get; init; }
        public decimal GrossAmount { get; init; }
    }
}
