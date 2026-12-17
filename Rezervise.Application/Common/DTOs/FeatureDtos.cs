using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.DTOs
{
    /// <summary>Mobil tek çağrıda özellik durumu + kota + eklenti bilgisi.</summary>
    public class FeatureEntitlementDto
    {
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public FeatureKind Kind { get; init; }
        public FeatureUnit Unit { get; init; }
        public FeatureSource Source { get; init; }
        public bool IsEnabled { get; init; }
        public bool IsConfigurable { get; init; }
        public bool CanDisable { get; init; }
        public string? GroupName { get; init; }
        public int? SortOrder { get; init; }
        public FeatureQuotaDto? Quota { get; init; }
        public FeatureAddOnInfoDto? AddOn { get; init; }
    }

    public class FeatureQuotaDto
    {
        public int? Included { get; init; }
        public int Used { get; init; }
        public int? Remaining { get; init; }
        public DateTime? PeriodEnd { get; init; }
    }

    public class FeatureAddOnInfoDto
    {
        public bool Active { get; init; }
        public int Quantity { get; init; }
        public decimal UnitNetAmount { get; init; }
        public string Currency { get; init; } = "TRY";
        public bool CancelAtPeriodEnd { get; init; }
        public DateTime? EndsAt { get; init; }
    }

    /// <summary>Dönemsel metered kullanım satırı.</summary>
    public class FeatureUsageDto
    {
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public FeatureUnit Unit { get; init; }
        public string Period { get; init; } = string.Empty;
        public int Used { get; init; }
        public int? Quota { get; init; }
        public int? Remaining { get; init; }
    }

    /// <summary>Özellik tercihi güncelleme gövdesi.</summary>
    public class SetFeaturePreferenceRequest
    {
        public bool Enabled { get; set; }
    }
}
