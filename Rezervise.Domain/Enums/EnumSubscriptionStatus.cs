namespace Rezervise.Domain.Enums
{
    /// <summary>
    /// İşletme aboneliğinin durumu (doküman Modül 14).
    /// Numaralar geriye uyumludur: mevcut Active=0, Expired=1, Cancelled=2
    /// değerleri korunur; yeni durumlar sona eklenir.
    /// </summary>
    public enum EnumSubscriptionStatus
    {
        /// <summary>Abonelik aktif; plan özellikleri kullanılabilir.</summary>
        Active = 0,

        /// <summary>Süre doldu veya yeni abonelikle değiştirildi.</summary>
        Expired = 1,

        /// <summary>İşletme aboneliği iptal etti; ay sonuna kadar erişim sürer.</summary>
        Cancelled = 2,

        /// <summary>Deneme dönemi; plan özellikleri kullanılabilir.</summary>
        Trial = 3,

        /// <summary>Ödeme alınamadı; dönem sonuna kadar erişim sürer.</summary>
        PastDue = 4,

        /// <summary>Yönetici tarafından askıya alındı; erişim yok.</summary>
        Suspended = 5
    }
}
