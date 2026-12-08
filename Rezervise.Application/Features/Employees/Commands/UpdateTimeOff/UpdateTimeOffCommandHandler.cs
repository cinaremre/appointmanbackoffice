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

                var isManager = EmployeeAuthorizationHelper.IsBusinessManager(_currentUser, business.OwnerId);
                var isSelf = employee.IsSelf(_currentUser.UserId.Value);

                if (request.BusinessId.HasValue && request.BusinessId.Value != employee.BusinessId)
                    return Result<Guid>.Failure(
                        Error.Forbidden("Çalışan bu işletmenin kapsamında değil."));

                // Kendi izni: aktörün CanEditOwnLeaves yetkisi. Başka çalışanın
                // izni: aktörün CanEditOthersLeaves yetkisi. İşletme yöneticisi
                // her ikisinde de yetkilidir.
                if (!isManager)
                {
                    var permissionSource = isSelf
                        ? employee
                        : await EmployeeAuthorizationHelper.FindCallerEmployeeAsync(
                            _employeeRepository, _currentUser.UserId.Value,
                            employee.BusinessId, cancellationToken);

                    var requiredPermission = isSelf
                        ? EnumEmployeePermission.CanEditOwnLeaves
                        : EnumEmployeePermission.CanEditOthersLeaves;

                    if (permissionSource is null ||
                        !permissionSource.HasPermission(requiredPermission))
                    {
                        return Result<Guid>.Failure(Error.Forbidden(isSelf
                            ? "Kendi izinlerinizi düzenleme yetkiniz yok."
                            : "Bu çalışanın izinlerini düzenleme yetkiniz yok."));
                    }
                }

                var now = _dateTimeService.ToBusinessLocalTime(_dateTimeService.UtcNow);

                // Başlamış izin düzenlenemez.
                if (now >= timeOff.StartDate)
                    return Result<Guid>.Failure(Error.BusinessRule("Başlamış izin düzenlenemez."));

                // İptal/reddedilmiş kayıtlar düzenlenemez.
                if (timeOff.Status != EnumTimeOffStatus.Pending &&
                    timeOff.Status != EnumTimeOffStatus.Approved)
                    return Result<Guid>.Failure(Error.BusinessRule("Bu izin düzenlenemez."));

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

                // Durum geçişi domain'de yönetilir: onaylı kaydı işletme sahibi
                // düzenlerse onaylı kalır, çalışan düzenlerse tekrar onaya düşer.
                timeOff.Update(
                    start,
                    end,
                    request.IsFullDay,
                    request.Type,
                    request.Reason,
                    isManager,
                    _currentUser.UserId.Value);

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
