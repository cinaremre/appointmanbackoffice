namespace Rezervise.Domain.Enums
{
    /// <summary>Otomatik ödeme talimatının durumu.</summary>
    public enum EnumMandateStatus
    {
        /// <summary>Sağlayıcı yapılandırılmadığı için talimat yerelde bekliyor.</summary>
        PendingProviderSetup = 0,

        /// <summary>Talimat sağlayıcıda aktif.</summary>
        Active = 1,

        /// <summary>İşletme sahibi talimatı iptal etti.</summary>
        Cancelled = 2,

        /// <summary>Sağlayıcı talimatı reddetti.</summary>
        Failed = 3
    }
}
