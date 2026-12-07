using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.CancelTimeOff
{
    public class CancelTimeOffCommandHandler : IRequestHandler<CancelTimeOffCommand, Result<Guid>>
    {
        private readonly IRepository<EmployeeTimeOff> _timeOffRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeService _dateTimeService;

        public CancelTimeOffCommandHandler(
            IRepository<EmployeeTimeOff> timeOffRepository,
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IDateTimeService dateTimeService)
        {
            _timeOffRepository = timeOffRepository;
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _dateTimeService = dateTimeService;
        }

        public async Task<Result<Guid>> Handle(CancelTimeOffCommand request, CancellationToken cancellationToken)
        {
            try
            {
                if (_currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized());

                var timeOff = await _timeOffRepository.GetByIdAsync(request.TimeOffId, cancellationToken);
                if (timeOff is null || timeOff.IsDeleted)
                    return Result<Guid>.Failure(Error.NotFound("İzin", request.TimeOffId.ToString()));

                var employee = await _employeeRepository.GetByIdAsync(timeOff.EmployeeId, cancellationToken);
                if (employee is null)
                    return Result<Guid>.Failure(Error.NotFound("Çalışan", timeOff.EmployeeId.ToString()));

                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", employee.BusinessId.ToString()));

                var isManager = CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId);
                var isSelf = employee.IsSelf(_currentUser.UserId.Value);

                if (request.BusinessId.HasValue && request.BusinessId.Value != employee.BusinessId)
                    return Result<Guid>.Failure(
                        Error.Forbidden("Çalışan bu işletmenin kapsamında değil."));

                var now = _dateTimeService.ToBusinessLocalTime(_dateTimeService.UtcNow);

                // Süresi geçmiş izne kimse dokunamaz.
                if (now > timeOff.EndDate)
                    return Result<Guid>.Failure(Error.BusinessRule("Süresi dolmuş izin iptal edilemez."));

                // Başladıktan sonra yalnızca yönetici iptal edebilir.
                if (now >= timeOff.StartDate && !isManager)
                    return Result<Guid>.Failure(Error.Unauthorized("Başlamış izni yalnızca yönetici iptal edebilir."));

                // Başlamadan önce: yönetici veya çalışanın kendisi.
                if (!isManager && !isSelf)
                    return Result<Guid>.Failure(Error.Unauthorized("Bu izni iptal etme yetkiniz yok."));

                timeOff.Cancel(_currentUser.UserId.Value.ToString());

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(timeOff.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("İzin iptal edilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
