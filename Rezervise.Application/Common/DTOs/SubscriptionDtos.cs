using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.DTOs
{
    /// <summary>Plan + o dönem için geçerli fiyat dökümü.</summary>
    public class SubscriptionPlanOfferDto
    {
        public Guid PlanId { get; init; }
        public string PlanName { get; init; } = string.Empty;

        /// <summary>Paketin izin verdiği en fazla aktif personel sayısı.</summary>
        public int MaxEmployeeCount { get; init; }

        public EnumBillingPeriod BillingPeriod { get; init; }
        public Guid PriceId { get; init; }
        public decimal NetAmount { get; init; }
        public decimal VatRate { get; init; }
        public decimal VatAmount { get; init; }
        public decimal GrossAmount { get; init; }
        public string Currency { get; init; } = string.Empty;
        public DateTime ValidFrom { get; init; }
        public DateTime? ValidTo { get; init; }
    }

    /// <summary>İşletmenin abonelik özeti.</summary>
    public class SubscriptionSummaryDto
    {
        public Guid Id { get; init; }
        public Guid BusinessId { get; init; }
        public Guid PlanId { get; init; }
        public string PlanName { get; init; } = string.Empty;
        public EnumSubscriptionStatus Status { get; init; }
        public EnumBillingPeriod BillingPeriod { get; init; }
        public DateTime StartAt { get; init; }
        public DateTime? TrialEndsAt { get; init; }
        public DateTime? CurrentPeriodStart { get; init; }
        public DateTime? CurrentPeriodEnd { get; init; }
        public DateTime? CancelEffectiveAt { get; init; }
        public decimal? NetAmount { get; init; }
        public decimal? VatRate { get; init; }
        public decimal? GrossAmount { get; init; }
        public string? Currency { get; init; }
        public bool AutoRenew { get; init; }
        public bool HasAccess { get; init; }

        /// <summary>İşletmenin eklentileri (aktif/planlanan/kapsananlar).</summary>
        public IReadOnlyList<AddOnSummaryDto> AddOns { get; init; } = Array.Empty<AddOnSummaryDto>();

        /// <summary>Plan + faturalanabilir eklentiler toplamı (KDV hariç).</summary>
        public decimal? TotalNetAmount { get; init; }

        /// <summary>Plan + faturalanabilir eklentiler toplamı KDV tutarı.</summary>
        public decimal? TotalVatAmount { get; init; }

        /// <summary>Plan + faturalanabilir eklentiler toplamı (KDV dahil).</summary>
        public decimal? TotalGrossAmount { get; init; }
    }

    /// <summary>Ödeme ve iade kaydı.</summary>
    public class SubscriptionPaymentDto
    {
        public Guid Id { get; init; }
        public Guid BusinessId { get; init; }
        public Guid SubscriptionId { get; init; }
        public EnumSubscriptionPaymentStatus Status { get; init; }
        public EnumBillingPeriod BillingPeriod { get; init; }
        public decimal NetAmount { get; init; }
        public decimal VatRate { get; init; }
        public decimal VatAmount { get; init; }
        public decimal GrossAmount { get; init; }
        public string Currency { get; init; } = string.Empty;
        public DateTime PeriodStart { get; init; }
        public DateTime PeriodEnd { get; init; }
        public DateTime? PaidAt { get; init; }
        public string Provider { get; init; } = string.Empty;
        public string? ProviderTransactionId { get; init; }
        public bool IsRefund { get; init; }
        public Guid? RefersToPaymentId { get; init; }
        public EnumInvoiceStatus InvoiceStatus { get; init; }
        public string? InvoiceNumber { get; init; }

        /// <summary>Ödeme kalemleri (plan, add-on, fark, indirim).</summary>
        public IReadOnlyList<SubscriptionPaymentLineDto> Lines { get; init; }
            = Array.Empty<SubscriptionPaymentLineDto>();
    }

    /// <summary>Faturalandırma kuyruğu satırı.</summary>
    public class BillingQueueItemDto
    {
        public Guid PaymentId { get; init; }
        public Guid BusinessId { get; init; }
        public string BusinessName { get; init; } = string.Empty;
        public Guid SubscriptionId { get; init; }
        public string PlanName { get; init; } = string.Empty;
        public decimal NetAmount { get; init; }
        public decimal VatAmount { get; init; }
        public decimal GrossAmount { get; init; }
        public string Currency { get; init; } = string.Empty;
        public DateTime PeriodStart { get; init; }
        public DateTime PeriodEnd { get; init; }
        public DateTime? PaidAt { get; init; }
        public EnumInvoiceStatus InvoiceStatus { get; init; }
        public string? InvoiceNumber { get; init; }
    }

    /// <summary>Otomatik ödeme talimatı.</summary>
    public class AutoPaymentMandateDto
    {
        public Guid Id { get; init; }
        public Guid BusinessId { get; init; }
        public Guid? SubscriptionId { get; init; }
        public string Provider { get; init; } = string.Empty;
        public EnumMandateStatus Status { get; init; }
        public string? ProviderReference { get; init; }
        public DateTime? CancelledAt { get; init; }
        public DateTime? LastChargedAt { get; init; }
    }

    /// <summary>Trial uzatma sonucu.</summary>
    public class TrialExtensionResultDto
    {
        public Guid SubscriptionId { get; init; }
        public DateTime PreviousTrialEndsAt { get; init; }
        public DateTime NewTrialEndsAt { get; init; }
        public int ExtendedDays { get; init; }
    }

    /// <summary>Fiyat değişikliği push tetikleme sonucu.</summary>
    public class PriceChangeNotificationResultDto
    {
        public Guid PlanId { get; init; }
        public int AffectedSubscriptionCount { get; init; }
        public int NotifiedSubscriptionCount { get; init; }
    }

    /// <summary>Satın alma sonucu: abonelik + (varsa) ödeme.</summary>
    public class PurchaseSubscriptionResultDto
    {
        public SubscriptionSummaryDto Subscription { get; init; } = new();
        public SubscriptionPaymentDto? Payment { get; init; }
        public bool StartedTrial { get; init; }
    }

    /// <summary>İade talebi sonucu.</summary>
    public class SubscriptionRefundResultDto
    {
        public Guid PaymentId { get; init; }
        public Guid RefundPaymentId { get; init; }
        public decimal RefundAmount { get; init; }
        public string Currency { get; init; } = string.Empty;
    }

    /// <summary>Paket yükseltme/alt pakete geçiş sonucu.</summary>
    public class PlanChangeResultDto
    {
        /// <summary>"Upgrade" veya "Downgrade".</summary>
        public string ChangeType { get; init; } = string.Empty;

        /// <summary>Değişikliğin yürürlüğe girdiği an (UTC).</summary>
        public DateTime? EffectiveAt { get; init; }

        /// <summary>Alt pakete geçiş ay sonuna ertelendiyse true.</summary>
        public bool IsScheduled { get; init; }

        /// <summary>Yıllık geçişte içeride kalan süreden düşülen tutar.</summary>
        public decimal CreditApplied { get; init; }

        /// <summary>Masterpass ile tahsil edilen tutar.</summary>
        public decimal ChargeAmount { get; init; }

        public string Currency { get; init; } = string.Empty;
        public SubscriptionSummaryDto Subscription { get; init; } = new();
        public SubscriptionPaymentDto? Payment { get; init; }
    }

    /// <summary>Paket önerisi (üst/alt paket bilgisi).</summary>
    public class SubscriptionPlanSuggestionDto
    {
        public Guid PlanId { get; init; }
        public string PlanName { get; init; } = string.Empty;
        public int MaxEmployeeCount { get; init; }
        public decimal? MonthlyGrossAmount { get; init; }
        public decimal? YearlyGrossAmount { get; init; }
        public string Currency { get; init; } = string.Empty;
    }

    /// <summary>Personel pasifleştirme sonucu ve alt paket önerisi.</summary>
    public class EmployeeDeactivationResultDto
    {
        public Guid EmployeeId { get; init; }
        public int ActiveEmployeeCount { get; init; }
        public int? PlanMaxEmployeeCount { get; init; }

        /// <summary>Personel sayısı paket kapasitesinin altına düştüyse true.</summary>
        public bool DowngradeSuggested { get; init; }

        public string? Message { get; init; }
        public SubscriptionPlanSuggestionDto? SuggestedPlan { get; init; }
    }
}
