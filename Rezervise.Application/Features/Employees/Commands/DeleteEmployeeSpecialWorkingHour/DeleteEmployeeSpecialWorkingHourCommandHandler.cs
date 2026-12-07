using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.DeleteEmployeeSpecialWorkingHour
{
    public class DeleteEmployeeSpecialWorkingHourCommandHandler
        : IRequestHandler<DeleteEmployeeSpecialWorkingHourCommand, Result<Guid>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<EmployeeSpecialWorkingHour> _specialHourRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public DeleteEmployeeSpecialWorkingHourCommandHandler(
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
            DeleteEmployeeSpecialWorkingHourCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (_currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized());

                var specialHour = await _specialHourRepository.GetByIdAsync(
                    request.SpecialWorkingHourId, cancellationToken);

                if (specialHour is null || specialHour.IsDeleted || specialHour.EmployeeId != request.EmployeeId)
                    return Result<Guid>.Failure(
                        Error.NotFound("Özel çalışma saati", request.SpecialWorkingHourId.ToString()));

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

                if (!isManager && !(isSelf && employee.CanManageOwnSpecialWorkingHours))
                    return Result<Guid>.Failure(
                        Error.Forbidden("Özel çalışma saati silme yetkiniz yok."));

                specialHour.SoftDelete();
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(specialHour.Id);
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(
                    Error.Internal("Özel çalışma saati silinirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
