using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.CreateEmployeeSpecialWorkingHour
{
    public class CreateEmployeeSpecialWorkingHourCommandHandler
        : IRequestHandler<CreateEmployeeSpecialWorkingHourCommand, Result<Guid>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<EmployeeSpecialWorkingHour> _specialHourRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CreateEmployeeSpecialWorkingHourCommandHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IRepository<EmployeeSpecialWorkingHour> specialHourRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _specialHourRepository = specialHourRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<Guid>> Handle(
            CreateEmployeeSpecialWorkingHourCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (_currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized());

                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null || employee.IsDeleted)
                    return Result<Guid>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", employee.BusinessId.ToString()));

                var isManager = CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId);
                var isSelf = employee.IsSelf(_currentUser.UserId.Value);

                if (request.BusinessId.HasValue && request.BusinessId.Value != employee.BusinessId)
                    return Result<Guid>.Failure(
                        Error.Forbidden("Çalışan bu işletmenin kapsamında değil."));

                // Kendi kaydi: aktörün CanEditOwnSpecialHours yetkisi; başka
                // çalışanın kaydı: aktörün CanEditOthersSpecialHours yetkisi.
                // İşletme yöneticisi her zaman yetkilidir.
                if (!isManager)
                {
                    var permissionSource = isSelf
                        ? employee
                        : await EmployeeAuthorizationHelper.FindCallerEmployeeAsync(
                            _employeeRepository, _currentUser.UserId.Value,
                            employee.BusinessId, cancellationToken);

                    var requiredPermission = isSelf
                        ? Rezervise.Domain.Enums.EnumEmployeePermission.CanEditOwnSpecialHours
                        : Rezervise.Domain.Enums.EnumEmployeePermission.CanEditOthersSpecialHours;

                    if (permissionSource is null ||
                        !permissionSource.HasPermission(requiredPermission))
                    {
                        return Result<Guid>.Failure(
                            Error.Forbidden("Özel çalışma saati tanımlama yetkiniz yok."));
                    }
                }

                var date = request.Date.Date;

                var existing = await _specialHourRepository.FindAsync(
                    x => x.EmployeeId == employee.Id && x.Date == date && !x.IsDeleted,
                    cancellationToken);

                if (existing.Count > 0)
                    return Result<Guid>.Failure(
                        Error.Conflict("Bu tarih için zaten özel çalışma saati tanımlı."));

                var specialHour = request.IsClosed
                    ? CreateClosed(employee.Id, date)
                    : new EmployeeSpecialWorkingHour(
                        employee.Id,
                        date,
                        request.StartTime,
                        request.EndTime,
                        request.BreakStartTime,
                        request.BreakEndTime);

                // Yönetici oluşturduysa doğrudan onaylıdır. Çalışan kendi
                // kaydını oluşturduysa onay zorunluluğu bayrağına göre
                // Pending veya Approved başlar.
                // Yonetici olusturduysa onay sarti aranmaz; calisan kendi kaydini
                // olusturduysa onay sarti ilgili bayraktan okunur.
                var requiresApproval = !isManager && employee.SpecialWorkingHourApprovalRequired;
                specialHour.Submit(requiresApproval, _currentUser.UserId.Value);

                await _specialHourRepository.AddAsync(specialHour, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(specialHour.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(
                    Error.Internal("Özel çalışma saati eklenirken bir hata oluştu.", ex.Message));
            }
        }

        private static EmployeeSpecialWorkingHour CreateClosed(Guid employeeId, DateTime date)
        {
            var specialHour = new EmployeeSpecialWorkingHour(
                employeeId, date, TimeSpan.Zero, TimeSpan.FromHours(1));
            specialHour.Close();
            return specialHour;
        }
    }
}
