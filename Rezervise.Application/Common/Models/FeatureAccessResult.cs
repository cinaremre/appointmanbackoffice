using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.Models
{
    /// <summary>
    /// İşletme bazında çözümlenmiş efektif özellik durumu, kaynağı ve
    /// dönemsel kota kullanımı. Entitlement kararının tek taşıyıcısıdır.
    /// </summary>
    public sealed class FeatureAccessResult
    {
        public Guid? TrialId { get; init; }
        public Guid FeatureId { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public FeatureKind Kind { get; init; }
        public bool IsEnabled { get; init; }
        public FeatureSource Source { get; init; }
        public int? Quota { get; init; }
        public int Used { get; init; }
        public int? Remaining { get; init; }
        public bool CanDisable { get; init; }
        public bool IsConfigurable { get; init; }
        public FeatureUnit Unit { get; init; }
    }
}
