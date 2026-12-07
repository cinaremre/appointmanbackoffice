namespace Rezervise.Domain.Enums
{
    /// <summary>
    /// Çalışanın kendi oluşturduğu kayıtların (örn. özel çalışma saati)
    /// işletme yöneticisi tarafından onaylanma durumu.
    /// </summary>
    public enum EnumApprovalStatus
    {
        /// <summary>Yönetici onayı bekliyor; kayıt müsaitliğe uygulanmaz.</summary>
        Pending = 0,

        /// <summary>Yönetici tarafından onaylandı; kayıt müsaitliğe uygulanır.</summary>
        Approved = 1,

        /// <summary>Yönetici tarafından reddedildi; kayıt geçersizdir.</summary>
        Rejected = 2
    }
}
