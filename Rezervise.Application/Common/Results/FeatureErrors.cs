namespace Rezervise.Application.Common.Results
{
    /// <summary>
    /// Prompt §0.5'te tanımlı entitlement / add-on hata kodları.
    /// Controller katmanı Code alanına göre HTTP durumuna çevirir.
    /// </summary>
    public static class FeatureErrors
    {
        public const string NotEnabledCode = "FEATURE_NOT_ENABLED";
        public const string QuotaExceededCode = "FEATURE_QUOTA_EXCEEDED";
        public const string NotInPlanCode = "FEATURE_NOT_IN_PLAN";
        public const string AddOnAlreadyActiveCode = "ADDON_ALREADY_ACTIVE";
        public const string AddOnNotAvailableCode = "ADDON_NOT_AVAILABLE";
        public const string AddOnCancelScheduledCode = "ADDON_CANCEL_SCHEDULED";
        public const string CoreImmutableCode = "FEATURE_CORE_IMMUTABLE";
        public const string PlanChangeBlockedCode = "PLAN_CHANGE_BLOCKED";

        public static Error NotEnabled(string? detail = null)
            => new(NotEnabledCode, "Bu özellik işletmeniz için etkin değil.", detail);

        public static Error QuotaExceeded(string? detail = null)
            => new(QuotaExceededCode, "Bu dönem için özellik kotanız doldu.", detail);

        public static Error NotInPlan(string? detail = null)
            => new(NotInPlanCode, "Plan değişikliği mevcut bir eklentiyi kapsam dışında bırakıyor.", detail);

        public static Error AddOnAlreadyActive(string? detail = null)
            => new(AddOnAlreadyActiveCode, "Bu eklenti zaten aktif.", detail);

        public static Error AddOnNotAvailable(string? detail = null)
            => new(AddOnNotAvailableCode, "Bu eklenti şu anda satın alınabilir değil.", detail);

        public static Error AddOnCancelScheduled(string? detail = null)
            => new(AddOnCancelScheduledCode, "Bu eklenti için iptal zaten planlanmış.", detail);

        public static Error CoreImmutable(string? detail = null)
            => new(CoreImmutableCode, "Zorunlu (core) özellikler kapatılamaz.", detail);

        public static Error PlanChangeBlocked(string? detail = null)
            => new(PlanChangeBlockedCode, "Plan değişikliği mevcut add-on veya limit nedeniyle yapılamıyor.", detail);
    }
}
