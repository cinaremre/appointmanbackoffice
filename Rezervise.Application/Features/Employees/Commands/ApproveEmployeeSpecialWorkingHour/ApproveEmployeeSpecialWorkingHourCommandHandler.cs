using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.ApproveEmployeeSpecialWorkingHour
{
    public class ApproveEmployeeSpecialWorkingHourCommandHandler
        : IRequestHandler<ApproveEmployeeSpecialWorkingHourCommand, Result<Guid>>
    {
        private readonly IRepository<EmployeeSpecialWorkingHour> _specialHourRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ApproveEmployeeSpecialWorkingHourCommandHandler(
            IRepository<EmployeeSpecialWorkingHour> specialHourRepository,
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _specialHourRepository = specialHourRepository;
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<Guid>> Handle(
            ApproveEmployeeSpecialWorkingHourCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized("Auth.Unauthorized"));

                var specialHour = await _specialHourRepository.GetByIdAsync(
                    request.SpecialWorkingHourId, cancellationToken);
                if (specialHour is null || specialHour.IsDeleted)
                    return Result<Guid>.Failure(
                        Error.NotFound("Özel çalışma saati", request.SpecialWorkingHourId.ToString()));

                if (request.EmployeeId.HasValue && specialHour.EmployeeId != request.EmployeeId.Value)
                    return Result<Guid>.Failure(
                        Error.Forbidden("Özel çalışma saati bu çalışana ait değil."));

                var employee = await _employeeRepository.GetByIdAsync(
                    specialHour.EmployeeId, cancellationToken);
                if (employee is null || employee.IsDeleted)
                    return Result<Guid>.Failure(
                        Error.NotFound("Çalışan", specialHour.EmployeeId.ToString()));

                if (request.BusinessId.HasValue && employee.BusinessId != request.BusinessId.Value)
                    return Result<Guid>.Failure(
                        Error.Forbidden("Çalışan bu işletmenin kapsamında değil."));

                var business = await _businessRepository.GetByIdAsync(
                    employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(
                        Error.NotFound("İşletme", employee.BusinessId.ToString()));

                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(
                        Error.Forbidden("Bu özel çalışma saatini onaylama yetkiniz yok."));

                specialHour.Approve(_currentUser.UserId.Value.ToString());
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(specialHour.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal(
                    "Özel çalışma saati onaylanırken bir hata oluştu.", ex.Message));
            }
        }
    }
}
