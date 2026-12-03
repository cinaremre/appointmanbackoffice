namespace Rezervise.Domain.Enums
{
    /// <summary>
    /// Çalışan izin kaydının yaşam döngüsü durumu.
    /// </summary>
    public enum EnumTimeOffStatus
    {
        /// <summary>Onay bekliyor.</summary>
        Pending = 0,

        /// <summary>İşletme yöneticisi tarafından onaylandı.</summary>
        Approved = 1,

        /// <summary>İptal edildi (çalışan veya yönetici).</summary>
        Cancelled = 2,

        /// <summary>Yönetici tarafından reddedildi.</summary>
        Rejected = 3
    }
}
