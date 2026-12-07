using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.SetEmployeePermissions
{
    /// <summary>
    /// Çalışan bazlı self-servis yetkileri günceller. Yalnızca işletme
    /// yöneticisi (işletme sahibi veya platform yöneticisi) çağırabilir.
    /// </summary>
    public class SetEmployeePermissionsCommand : IRequest<Result<Guid>>
    {
        public Guid BusinessId { get; set; }
        public Guid EmployeeId { get; set; }

        // Asagidaki alanlar null birakilirsa mevcut deger korunur; boylece
        // kismi guncelleme geriye donuk uyumlu kalir ve gonderilmeyen
        // yetkiler yanlislikla sifirlanmaz.

        /// <summary>Çalışan listesini görüntüleme yetkisi.</summary>
        public bool? CanListEmployees { get; set; }

        /// <summary>Kendi haftalık çalışma saatlerini düzenleme yetkisi.</summary>
        public bool? CanManageOwnWorkingHours { get; set; }

        /// <summary>Kendi izin talebini oluşturma yetkisi.</summary>
        public bool? CanManageOwnTimeOffs { get; set; }

        /// <summary>
        /// Kendi izin talebini oluşturma yetkisi (acik bayrak adi).
        /// Gonderildiginde CanManageOwnTimeOffs ile ayni kalici bayragi
        /// gunceller; boylece iki ad da geriye donuk uyumlu kalir.
        /// </summary>
        public bool? CanRequestOwnLeave { get; set; }

        /// <summary>Kendi özel çalışma saatlerini düzenleme yetkisi.</summary>
        public bool? CanManageOwnSpecialWorkingHours { get; set; }

        /// <summary>
        /// Çalışan kendi özel çalışma saatini değiştirdiğinde onay gereksin.
        /// </summary>
        public bool? SpecialWorkingHourApprovalRequired { get; set; }

        /// <summary>Kendi izinlerini (oluşturulmuş kayıtları) düzenleme yetkisi.</summary>
        public bool? CanEditOwnLeaves { get; set; }

        // Asagidaki alanlar null birakilirsa mevcut deger korunur; boylece
        // kismi guncelleme geriye donuk uyumlu kalir.

        /// <summary>İşletmeye yeni çalışan ekleme yetkisi.</summary>
        public bool? CanCreateEmployee { get; set; }

        /// <summary>Çalışan için giriş hesabı oluşturma yetkisi.</summary>
        public bool? CanCreateEmployeeAccount { get; set; }

        /// <summary>Tüm çalışanların çalışma saatlerini düzenleme yetkisi.</summary>
        public bool? CanEditAllWorkingHours { get; set; }

        /// <summary>Başka çalışan adına izin oluşturma yetkisi.</summary>
        public bool? CanAddLeaveForOthers { get; set; }

        /// <summary>Başka çalışanın izinlerini düzenleme yetkisi.</summary>
        public bool? CanEditOthersLeaves { get; set; }

        /// <summary>Başka çalışanın özel çalışma saatlerini düzenleme yetkisi.</summary>
        public bool? CanEditOthersSpecialHours { get; set; }

        /// <summary>Çalışan kendi iznini oluştururken/düzenlerken onay gereksin.</summary>
        public bool? RequireApprovalForOwnLeave { get; set; }

        /// <summary>Denetim kaydına yazılacak opsiyonel gerekçe.</summary>
        public string? Reason { get; set; }
    }
}
