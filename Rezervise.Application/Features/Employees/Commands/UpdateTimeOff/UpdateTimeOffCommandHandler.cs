using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.UpdateTimeOff
{
    public class UpdateTimeOffCommandHandler : IRequestHandler<UpdateTimeOffCommand, Result<Guid>>
    {
        private readonly IRepository<EmployeeTimeOff> _timeOffRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeService _dateTimeService;

        public UpdateTimeOffCommandHandler(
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

        public async Task<Result<Guid>> Handle(UpdateTimeOffCommand request, CancellationToken cancellationToken)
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
                var isSelf = employee.UserId == _currentUser.UserId.Value;

                if (!isManager && !isSelf)
                    return Result<Guid>.Failure(Error.Unauthorized("Bu izni düzenleme yetkiniz yok."));

                var now = _dateTimeService.ToBusinessLocalTime(_dateTimeService.UtcNow);

                // Başlamış veya onaylanmış izin düzenlenemez.
                if (now >= timeOff.StartDate)
                    return Result<Guid>.Failure(Error.BusinessRule("Başlamış izin düzenlenemez."));

                if (timeOff.Status != EnumTimeOffStatus.Pending)
                    return Result<Guid>.Failure(Error.BusinessRule("Yalnızca onay bekleyen izinler düzenlenebilir."));

                var (start, end) = CreateTimeOff.CreateTimeOffCommandHandler.Normalize(
                    request.StartDate, request.EndDate, request.IsFullDay);

                var isStartInPast = request.IsFullDay
                    ? start.Date < now.Date
                    : start < now;

                if (isStartInPast)
                    return Result<Guid>.Failure(Error.BusinessRule("Başlangıç tarihi geçmişte olamaz."));

                // Kendisi hariç aynı çalışanın çakışan izni olmamalı.
                var overlapping = await _timeOffRepository.FindAsync(
                    t => t.Id != timeOff.Id &&
                         t.EmployeeId == timeOff.EmployeeId &&
                         !t.IsDeleted &&
                         t.StartDate < end &&
                         t.EndDate > start,
                    cancellationToken);

                if (overlapping.Count > 0)
                    return Result<Guid>.Failure(Error.Conflict("Bu tarih aralığında zaten izin var."));

                timeOff.Update(start, end, request.IsFullDay, request.Type, request.Reason);

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(timeOff.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("İzin düzenlenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
