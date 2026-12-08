using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Common.Authorization
{
    /// <summary>
    /// Çalışan yetkilerinin tek kontrol noktası. İşletme yöneticisi (işletme
    /// sahibi veya platform yöneticisi) her yetkide koşulsuz yetkilidir;
    /// diğer çalışanlar için <see cref="Employee"/> üzerindeki ilgili bayrak
    /// dikkate alınır.
    ///
    /// Aktör kimliği her zaman JWT'den gelir; istek gövdesindeki kullanıcı
    /// kimlikleri yetki kaynağı değildir.
    /// </summary>
    public static class EmployeeAuthorizationHelper
    {
        /// <summary>
        /// Aktör, çalışanın bağlı olduğu işletmenin yöneticisi mi?
        /// </summary>
        /// <param name="currentUser">Ambient kimlik.</param>
        /// <param name="businessOwnerId">İşletme sahibinin kullanıcı kimliği.</param>
        public static bool IsBusinessManager(ICurrentUserService currentUser, Guid businessOwnerId)
            => CallerAuthorization.CanActForBusiness(currentUser, businessOwnerId);

        /// <summary>
        /// Çağıran kullanıcının işletmedeki çalışan kaydını bulur. Yetki
        /// bayrakları hedef çalışanın değil, işlemi yapan aktörün kaydında
        /// tutulur; bu yüzden başka çalışan adına yapılan işlemlerde aktörün
        /// kaydı bu metotla çözülür.
        /// </summary>
        /// <param name="employeeRepository">Çalışan deposu.</param>
        /// <param name="callerUserId">JWT'den gelen aktör kimliği.</param>
        /// <param name="businessId">İşlemin yapıldığı işletme.</param>
        /// <param name="cancellationToken">İptal belirteci.</param>
        /// <returns>Aktörün çalışan kaydı; bulunamazsa null.</returns>
        public static async Task<Employee?> FindCallerEmployeeAsync(
            IRepository<Employee> employeeRepository,
            Guid callerUserId,
            Guid businessId,
            CancellationToken cancellationToken = default)
        {
            var callers = await employeeRepository.FindAsync(
                e => e.BusinessId == businessId &&
                     e.UserId == callerUserId &&
                     !e.IsDeleted,
                cancellationToken);

            return callers.FirstOrDefault();
        }

        /// <summary>
        /// Aktör bu çalışan için verilen yetkiye sahip mi? İşletme yöneticisi
        /// her zaman yetkilidir.
        /// </summary>
        /// <param name="employee">Yetkinin değerlendirileceği çalışan.</param>
        /// <param name="isManager">Aktör işletme yöneticisi mi.</param>
        /// <param name="permission">Sorgulanan yetki.</param>
        public static bool HasPermission(
            Employee employee,
            bool isManager,
            EnumEmployeePermission permission)
        {
            if (isManager)
                return true;

            return employee.HasPermission(permission);
        }

        /// <summary>
        /// Yetki yoksa <see cref="Error.Forbidden(string)"/> döndürür; yetki varsa
        /// null döner ve çağıran akışa devam eder.
        /// </summary>
        /// <param name="employee">Yetkinin değerlendirileceği çalışan.</param>
        /// <param name="isManager">Aktör işletme yöneticisi mi.</param>
        /// <param name="permission">Gerekli yetki.</param>
        /// <param name="message">Kullanıcıya gösterilecek Türkçe mesaj.</param>
        public static Error? EnsurePermission(
            Employee employee,
            bool isManager,
            EnumEmployeePermission permission,
            string message)
        {
            return HasPermission(employee, isManager, permission)
                ? null
                : Error.Forbidden(message);
        }

        /// <summary>
        /// Aktörün kendi kaydı üzerinde işlem yapıp yapamayacağını belirler.
        /// Kendi kaydı için yetki bayrağına, başka çalışan için yönetici
        /// yetkisine bakılır.
        /// </summary>
        /// <param name="employee">Hedef çalışan.</param>
        /// <param name="callerUserId">Aktörün kullanıcı kimliği.</param>
        /// <param name="isManager">Aktör işletme yöneticisi mi.</param>
        /// <param name="ownPermission">Kendi kaydı için gerekli yetki.</param>
        /// <param name="othersPermission">Başka çalışan için gerekli yetki.</param>
        /// <returns>Yetki varsa true.</returns>
        public static bool CanActOnEmployee(
            Employee employee,
            Guid callerUserId,
            bool isManager,
            EnumEmployeePermission ownPermission,
            EnumEmployeePermission othersPermission)
        {
            if (isManager)
                return true;

            return employee.IsSelf(callerUserId)
                ? employee.HasPermission(ownPermission)
                : employee.HasPermission(othersPermission);
        }

        /// <summary>
        /// <see cref="CanActOnEmployee"/> sonucunu <see cref="Error"/>'a çevirir.
        /// Yetki varsa null döner.
        /// </summary>
        public static Error? EnsureCanActOnEmployee(
            Employee employee,
            Guid callerUserId,
            bool isManager,
            EnumEmployeePermission ownPermission,
            EnumEmployeePermission othersPermission,
            string message)
        {
            return CanActOnEmployee(employee, callerUserId, isManager, ownPermission, othersPermission)
                ? null
                : Error.Forbidden(message);
        }
    }
}
