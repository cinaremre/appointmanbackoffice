using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.SetEmployeePermissions
{
    /// <summary>
    /// Çalışanın yetki bayraklarını günceller. Aktör kimliği JWT'den gelir;
    /// gövdedeki kullanıcı kimlikleri yetki kaynağı değildir. İşletme ve
    /// çalışan kapsamı birlikte doğrulanır.
    /// </summary>
    public class SetEmployeePermissionsCommandHandler
        : IRequestHandler<SetEmployeePermissionsCommand, Result<Guid>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public SetEmployeePermissionsCommandHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<Guid>> Handle(
            SetEmployeePermissionsCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized("Auth.Unauthorized"));

                var business = await _businessRepository.GetByIdAsync(
                    request.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(
                        Error.NotFound("İşletme", request.BusinessId.ToString()));

                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(
                        Error.Forbidden("Bu işletmenin çalışan yetkilerini düzenleyemezsiniz."));

                var employee = await _employeeRepository.GetByIdAsync(
                    request.EmployeeId, cancellationToken);
                if (employee is null || employee.IsDeleted)
                    return Result<Guid>.Failure(
                        Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                if (employee.BusinessId != request.BusinessId)
                    return Result<Guid>.Failure(
                        Error.Forbidden("Çalışan bu işletmenin kapsamında değil."));

                var oldValues =
                    $"{{\"canListEmployees\":{employee.CanListEmployees.ToString().ToLowerInvariant()}," +
                    $"\"canManageOwnWorkingHours\":{employee.CanManageOwnWorkingHours.ToString().ToLowerInvariant()}," +
                    $"\"canManageOwnTimeOffs\":{employee.CanManageOwnTimeOffs.ToString().ToLowerInvariant()}," +
                    $"\"canManageOwnSpecialWorkingHours\":{employee.CanManageOwnSpecialWorkingHours.ToString().ToLowerInvariant()}," +
                    $"\"specialWorkingHourApprovalRequired\":{employee.SpecialWorkingHourApprovalRequired.ToString().ToLowerInvariant()}}}";

                // Tum bayraklar yalnizca gonderildiginde uygulanir; null birakilan
                // alanlar mevcut degeri korur (kismi guncelleme, geriye donuk uyumlu).
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanListEmployees, request.CanListEmployees);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanEditOwnWorkingHours, request.CanManageOwnWorkingHours);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanRequestOwnLeave, request.CanManageOwnTimeOffs);
                // Acik bayrak adi (CanRequestOwnLeave) gonderildiginde ayni kalici
                // bayragi ezer; eski istemciler bozulmaz.
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanRequestOwnLeave, request.CanRequestOwnLeave);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanEditOwnLeaves, request.CanEditOwnLeaves);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanEditOwnSpecialHours, request.CanManageOwnSpecialWorkingHours);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanCreateEmployee, request.CanCreateEmployee);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanCreateEmployeeAccount, request.CanCreateEmployeeAccount);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanEditAllWorkingHours, request.CanEditAllWorkingHours);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanAddLeaveForOthers, request.CanAddLeaveForOthers);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanEditOthersLeaves, request.CanEditOthersLeaves);
                ApplyOptionalPermission(employee, Domain.Enums.EnumEmployeePermission.CanEditOthersSpecialHours, request.CanEditOthersSpecialHours);

                if (request.SpecialWorkingHourApprovalRequired.HasValue)
                    employee.SetSpecialWorkingHourApprovalRequired(request.SpecialWorkingHourApprovalRequired.Value);

                if (request.RequireApprovalForOwnLeave.HasValue)
                    employee.SetOwnLeaveApprovalRequired(request.RequireApprovalForOwnLeave.Value);

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                var newValues =
                    $"{{\"canListEmployees\":{employee.CanListEmployees.ToString().ToLowerInvariant()}," +
                    $"\"canManageOwnWorkingHours\":{employee.CanManageOwnWorkingHours.ToString().ToLowerInvariant()}," +
                    $"\"canManageOwnTimeOffs\":{employee.CanManageOwnTimeOffs.ToString().ToLowerInvariant()}," +
                    $"\"canEditOwnLeaves\":{employee.CanEditOwnLeaves.ToString().ToLowerInvariant()}," +
                    $"\"canManageOwnSpecialWorkingHours\":{employee.CanManageOwnSpecialWorkingHours.ToString().ToLowerInvariant()}," +
                    $"\"specialWorkingHourApprovalRequired\":{employee.SpecialWorkingHourApprovalRequired.ToString().ToLowerInvariant()}," +
                    $"\"canCreateEmployee\":{employee.CanCreateEmployee.ToString().ToLowerInvariant()}," +
                    $"\"canCreateEmployeeAccount\":{employee.CanCreateEmployeeAccount.ToString().ToLowerInvariant()}," +
                    $"\"canEditAllWorkingHours\":{employee.CanEditAllWorkingHours.ToString().ToLowerInvariant()}," +
                    $"\"canAddLeaveForOthers\":{employee.CanAddLeaveForOthers.ToString().ToLowerInvariant()}," +
                    $"\"canEditOthersLeaves\":{employee.CanEditOthersLeaves.ToString().ToLowerInvariant()}," +
                    $"\"canEditOthersSpecialHours\":{employee.CanEditOthersSpecialHours.ToString().ToLowerInvariant()}," +
                    $"\"requireApprovalForOwnLeave\":{employee.RequireApprovalForOwnLeave.ToString().ToLowerInvariant()}}}";

                await _auditSink.RecordAsync(
                    _currentUser.UserId.Value,
                    _currentUser.Roles.FirstOrDefault() ?? "BusinessOwner",
                    request.BusinessId,
                    "Employee",
                    employee.Id.ToString(),
                    "OwnerUpdateEmployeePermissions",
                    oldValues: oldValues,
                    newValues: newValues,
                    reason: request.Reason,
                    correlationId: _auditContext.CorrelationId,
                    ipAddress: _auditContext.IpAddress,
                    cancellationToken: cancellationToken);

                return Result<Guid>.Success(employee.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal(
                    "Çalışan yetkileri güncellenirken bir hata oluştu.", ex.Message));
            }
        }

        /// <summary>
        /// Opsiyonel bayragi yalnizca gonderildiginde uygular. null deger
        /// mevcut yetki durumunu korur (kismi guncelleme destegi).
        /// </summary>
        private static void ApplyOptionalPermission(
            Employee employee,
            Domain.Enums.EnumEmployeePermission permission,
            bool? value)
        {
            if (value.HasValue)
                employee.SetPermission(permission, value.Value);
        }
    }
}
