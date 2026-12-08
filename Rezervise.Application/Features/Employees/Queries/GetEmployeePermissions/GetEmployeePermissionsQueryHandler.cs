using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeePermissions
{
    /// <summary>
    /// Çalışanın yetki matrisini döndürür. Çalışan kendi yetkilerini her
    /// zaman görebilir; başka çalışanın yetkileri için işletme yöneticisi
    /// veya listeleme yetkisi gerekir.
    /// </summary>
    public class GetEmployeePermissionsQueryHandler
        : IRequestHandler<GetEmployeePermissionsQuery, Result<EmployeePermissionsDto>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly ICurrentUserService _currentUser;

        public GetEmployeePermissionsQueryHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<EmployeePermissionsDto>> Handle(
            GetEmployeePermissionsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                    return Result<EmployeePermissionsDto>.Failure(Error.Unauthorized());

                var callerId = _currentUser.UserId.Value;

                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null || employee.IsDeleted)
                    return Result<EmployeePermissionsDto>.Failure(
                        Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<EmployeePermissionsDto>.Failure(
                        Error.NotFound("İşletme", employee.BusinessId.ToString()));

                var isManager = EmployeeAuthorizationHelper.IsBusinessManager(_currentUser, business.OwnerId);
                var isSelf = employee.IsSelf(callerId);

                // Baska calisanin yetkilerini gormek icin yonetici olmak veya
                // aktorun kendi kaydinda calisan listeleme yetkisine sahip
                // olmak gerekir. Hedef calisanin bayragi yetki kaynagi degildir.
                if (!isManager && !isSelf)
                {
                    var caller = await EmployeeAuthorizationHelper.FindCallerEmployeeAsync(
                        _employeeRepository, callerId, employee.BusinessId, cancellationToken);

                    if (caller is null || !caller.CanListEmployees)
                    {
                        return Result<EmployeePermissionsDto>.Failure(
                            Error.Forbidden("Bu çalışanın yetkilerini görüntüleme yetkiniz yok."));
                    }
                }

                // Isletme yoneticisi tum islemleri yapabilir (plan K4 kurali);
                // DB'de bayrak dolu olmasa da yanit gercek yetkiyi yansitmali.
                var dto = new EmployeePermissionsDto
                {
                    EmployeeId = employee.Id,
                    IsManager = isManager,
                    CanListEmployees = isManager || employee.CanListEmployees,
                    CanCreateEmployee = isManager || employee.CanCreateEmployee,
                    CanCreateEmployeeAccount = isManager || employee.CanCreateEmployeeAccount,
                    CanEditAllWorkingHours = isManager || employee.CanEditAllWorkingHours,
                    CanEditOwnWorkingHours = isManager || employee.CanManageOwnWorkingHours,
                    CanAddLeaveForOthers = isManager || employee.CanAddLeaveForOthers,
                    CanRequestOwnLeave = isManager || employee.CanManageOwnTimeOffs,
                    CanEditOthersLeaves = isManager || employee.CanEditOthersLeaves,
                    CanEditOwnLeaves = isManager || employee.CanEditOwnLeaves,
                    CanEditOthersSpecialHours = isManager || employee.CanEditOthersSpecialHours,
                    CanEditOwnSpecialHours = isManager || employee.CanManageOwnSpecialWorkingHours,
                    RequireApprovalForOwnLeave = !isManager && employee.RequireApprovalForOwnLeave,
                    RequireApprovalForOwnSpecialHours =
                        !isManager && employee.SpecialWorkingHourApprovalRequired
                };

                return Result<EmployeePermissionsDto>.Success(dto);
            }
            catch (Exception ex)
            {
                return Result<EmployeePermissionsDto>.Failure(
                    Error.Internal("Çalışan yetkileri getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
