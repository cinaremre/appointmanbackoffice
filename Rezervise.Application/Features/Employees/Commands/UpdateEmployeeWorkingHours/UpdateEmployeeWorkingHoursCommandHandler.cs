using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours
{
    public class UpdateEmployeeWorkingHoursCommandHandler
        : IRequestHandler<UpdateEmployeeWorkingHoursCommand, Result<Guid>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<EmployeeWorkingHour> _workingHourRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public UpdateEmployeeWorkingHoursCommandHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IRepository<EmployeeWorkingHour> workingHourRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _workingHourRepository = workingHourRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<Guid>> Handle(UpdateEmployeeWorkingHoursCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Çalışan (çalışma saatleri yüklü).
                var employees = await _employeeRepository.FindWithIncludesAsync(
                    e => e.Id == request.EmployeeId && !e.IsDeleted,
                    new[] { nameof(Employee.WorkingHours) },
                    cancellationToken);

                var employee = employees.FirstOrDefault();
                if (employee is null)
                    return Result<Guid>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                // 1b. Yönetici ucundan gelen işletme kapsamı doğrulanır.
                if (request.BusinessId.HasValue && employee.BusinessId != request.BusinessId.Value)
                    return Result<Guid>.Failure(
                        Error.Forbidden("Çalışan bu işletmenin kapsamında değil."));

                // 2. İşletme + yetki: yalnızca işletme yöneticisi düzenleyebilir.
                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", employee.BusinessId.ToString()));

                var isManager = EmployeeAuthorizationHelper.IsBusinessManager(_currentUser, business.OwnerId);
                var isSelf = employee.IsSelf(_currentUser.UserId);

                // Kendi saatleri: aktörün CanEditOwnWorkingHours yetkisi. Başka
                // çalışanın saatleri: aktörün CanEditAllWorkingHours yetkisi.
                // İşletme yöneticisi her ikisinde de yetkilidir.
                if (!isManager)
                {
                    var permissionSource = isSelf
                        ? employee
                        : await EmployeeAuthorizationHelper.FindCallerEmployeeAsync(
                            _employeeRepository, _currentUser.UserId.Value,
                            employee.BusinessId, cancellationToken);

                    var requiredPermission = isSelf
                        ? EnumEmployeePermission.CanEditOwnWorkingHours
                        : EnumEmployeePermission.CanEditAllWorkingHours;

                    if (permissionSource is null ||
                        !permissionSource.HasPermission(requiredPermission))
                    {
                        return Result<Guid>.Failure(Error.Forbidden(isSelf
                            ? "Kendi çalışma saatlerinizi düzenleme yetkiniz yok."
                            : "Bu çalışanın çalışma saatlerini düzenleme yetkiniz yok."));
                    }
                }

                // 3. Mevcut saatleri kaldır (koleksiyondan çıkar + fiziksel sil).
                var existing = employee.WorkingHours.ToList();
                foreach (var workingHour in existing)
                    employee.RemoveWorkingHour(workingHour);

                foreach (var workingHour in existing)
                    await _workingHourRepository.DeleteAsync(workingHour, cancellationToken);

                // 4. Yeni saatleri ekle.
                foreach (var input in request.WorkingHours)
                {
                    var workingHour = new EmployeeWorkingHour(
                        employee.Id, input.DayOfWeek, input.StartTime, input.EndTime);

                    if (input.IsClosed)
                        workingHour.Close();

                    if (input.BreakStartTime.HasValue && input.BreakEndTime.HasValue)
                        workingHour.SetBreakTime(input.BreakStartTime, input.BreakEndTime);

                    employee.AddWorkingHour(workingHour);
                }

                // 5. Kaydet.
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(employee.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(
                    Error.Internal("Çalışan çalışma saatleri güncellenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
