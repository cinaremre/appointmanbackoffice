namespace Rezervise.Domain.Enums
{
    /// <summary>
    /// Çalışan bazında verilen/iptal edilen yetkilerin tip güvenli anahtarı.
    /// Her değer <see cref="Entities.Employee"/> üzerindeki ilgili bool özellikle
    /// birebir eşleşir; yetki kontrolü uygulama katmanında bu anahtar üzerinden
    /// yapılır.
    ///
    /// İşletme yöneticisi (işletme sahibi) bu bayraklardan bağımsız olarak tüm
    /// işlemleri yapabilir.
    /// </summary>
    public enum EnumEmployeePermission
    {
        /// <summary>Çalışan listesini görüntüleme.</summary>
        CanListEmployees = 0,

        /// <summary>İşletmeye yeni çalışan ekleme.</summary>
        CanCreateEmployee = 1,

        /// <summary>Çalışan için giriş hesabı (kullanıcı + şifre) oluşturma.</summary>
        CanCreateEmployeeAccount = 2,

        /// <summary>Tüm çalışanların haftalık çalışma saatlerini düzenleme.</summary>
        CanEditAllWorkingHours = 3,

        /// <summary>Kendi haftalık çalışma saatlerini düzenleme.</summary>
        CanEditOwnWorkingHours = 4,

        /// <summary>Başka çalışan adına izin oluşturma.</summary>
        CanAddLeaveForOthers = 5,

        /// <summary>Kendi adına izin talebi oluşturma ve düzenleme.</summary>
        CanRequestOwnLeave = 6,

        /// <summary>Başka çalışanın izinlerini düzenleme.</summary>
        CanEditOthersLeaves = 7,

        /// <summary>Kendi izinlerini düzenleme (onaylı izin tekrar onaya düşer).</summary>
        CanEditOwnLeaves = 8,

        /// <summary>Başka çalışanın özel çalışma saatlerini düzenleme.</summary>
        CanEditOthersSpecialHours = 9,

        /// <summary>Kendi özel çalışma saatlerini düzenleme.</summary>
        CanEditOwnSpecialHours = 10
    }
}
