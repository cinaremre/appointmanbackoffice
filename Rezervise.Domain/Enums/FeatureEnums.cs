namespace Rezervise.Domain.Enums
{
    /// <summary>
    /// Özellik sınıflandırması: zorunlu/ücretsiz core veya ücretli eklenti.
    /// </summary>
    public enum FeatureKind
    {
        Core = 0,
        AddOn = 1
    }

    /// <summary>
    /// Özellik kotasının ölçü birimi.
    /// </summary>
    public enum FeatureUnit
    {
        None = 0,
        Message = 1,
        Reservation = 2,
        Employee = 3
    }

    /// <summary>
    /// Efektif özellik erişiminin kaynağı (entitlement önceliği).
    /// </summary>
    public enum FeatureSource
    {
        None = 0,
        Core = 1,
        Plan = 2,
        AddOn = 3,
        Override = 4,
        Preference = 5,
        Trial = 6
    }

    /// <summary>
    /// İşletme eklentisinin yaşam döngüsü durumu.
    /// </summary>
    public enum BusinessFeatureAddOnStatus
    {
        Active = 0,
        Scheduled = 1,
        Cancelled = 2,
        Expired = 3,
        CoveredByPlan = 4
    }
}
