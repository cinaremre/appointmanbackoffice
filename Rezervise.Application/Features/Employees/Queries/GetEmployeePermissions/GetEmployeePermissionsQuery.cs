using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeePermissions
{
    /// <summary>
    /// Çalışanın self-servis yetkilerini döndürür. Mobil uygulama hangi
    /// ekranların/aksiyonların görünür olacağını bu yanıta göre belirler.
    /// </summary>
    public class GetEmployeePermissionsQuery : IRequest<Result<EmployeePermissionsDto>>
    {
        public Guid EmployeeId { get; set; }
    }

    /// <summary>
    /// Çalışan yetki matrisi. <see cref="IsManager"/> true ise çağıran
    /// işletme yöneticisidir ve tüm yetkiler açıktır.
    /// </summary>
    public class EmployeePermissionsDto
    {
        public Guid EmployeeId { get; set; }

        /// <summary>Çağıran kullanıcı işletme yöneticisi mi (tüm yetkiler açık).</summary>
        public bool IsManager { get; set; }

        public bool CanListEmployees { get; set; }

        public bool CanCreateEmployee { get; set; }

        public bool CanCreateEmployeeAccount { get; set; }

        public bool CanEditAllWorkingHours { get; set; }

        public bool CanEditOwnWorkingHours { get; set; }

        public bool CanAddLeaveForOthers { get; set; }

        public bool CanRequestOwnLeave { get; set; }

        public bool CanEditOthersLeaves { get; set; }

        public bool CanEditOwnLeaves { get; set; }

        public bool CanEditOthersSpecialHours { get; set; }

        public bool CanEditOwnSpecialHours { get; set; }

        /// <summary>Kendi izni oluşturulunca/düzenlenince yönetici onayı gerekir mi.</summary>
        public bool RequireApprovalForOwnLeave { get; set; }

        /// <summary>Kendi özel saati değişince yönetici onayı gerekir mi.</summary>
        public bool RequireApprovalForOwnSpecialHours { get; set; }
    }
}
