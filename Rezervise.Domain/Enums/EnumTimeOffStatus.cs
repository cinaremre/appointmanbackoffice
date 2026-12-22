namespace Rezervise.Domain.Enums
{
    /// <summary>
    /// Çalışan izin kaydının yaşam döngüsü durumu. API sözleşmesinde sayısal
    /// değer korunur; yanıtlarda ayrıca <c>statusName</c> alanı Türkçe görünen
    /// adı taşır.
    /// </summary>
    public enum EnumTimeOffStatus
    {
        /// <summary>0 - Onay Bekliyor</summary>
        Pending = 0,

        /// <summary>1 - Onaylandı</summary>
        Approved = 1,

        /// <summary>2 - İptal Edildi</summary>
        Cancelled = 2,

        /// <summary>3 - Reddedildi</summary>
        Rejected = 3
    }
}
