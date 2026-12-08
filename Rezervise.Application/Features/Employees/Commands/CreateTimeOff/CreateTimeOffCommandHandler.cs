using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.CreateTimeOff
{
    public class CreateTimeOffCommandHandler : IRequestHandler<CreateTimeOffCommand, Result<Guid>>
    {
        private readonly IRepository<EmployeeTimeOff> _timeOffRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CreateTimeOffCommandHandler(
            IRepository<EmployeeTimeOff> timeOffRepository,
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _timeOffRepository = timeOffRepository;
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<Guid>> Handle(CreateTimeOffCommand request, CancellationToken cancellationToken)
        {
            try
            {
                if (_currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized());

                var callerId = _currentUser.UserId.Value;

                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null || employee.IsDeleted)
                    return Result<Guid>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", employee.BusinessId.ToString()));

                var isManager = EmployeeAuthorizationHelper.IsBusinessManager(_currentUser, business.OwnerId);
                var isSelf = employee.IsSelf(callerId);

                if (request.BusinessId.HasValue && request.BusinessId.Value != employee.BusinessId)
                    return Result<Guid>.Failure(
                        Error.Forbidden("Çalışan bu işletmenin kapsamında değil."));

                // Kendi adina izin talebi her calisan icin serbesttir; talep
                // onay sartina gore yoneticiye duser. Baska calisan adina izin
                // icin aktorun kendi kaydindaki CanAddLeaveForOthers gerekir
                // (yonetici her zaman yetkili).
                if (!isSelf && !isManager)
                {
                    var caller = await EmployeeAuthorizationHelper.FindCallerEmployeeAsync(
                        _employeeRepository, callerId, employee.BusinessId, cancellationToken);

                    if (caller is null ||
                        !caller.HasPermission(EnumEmployeePermission.CanAddLeaveForOthers))
                    {
                        return Result<Guid>.Failure(
                            Error.Forbidden("Bu çalışan adına izin oluşturma yetkiniz yok."));
                    }
                }

                var (start, end) = Normalize(request.StartDate, request.EndDate, request.IsFullDay);

                // Aynı gün birden çok aralık serbesttir; yalnızca gerçek çakışma engellenir.
                var existing = await _timeOffRepository.FindAsync(
                    t => t.EmployeeId == employee.Id &&
                         !t.IsDeleted &&
                         t.StartDate < end &&
                         t.EndDate > start,
                    cancellationToken);

                if (existing.Count > 0)
                    return Result<Guid>.Failure(
                        Error.Conflict("Bu tarih aralığında zaten izin var."));

                var timeOff = new EmployeeTimeOff(
                    employee.Id,
                    employee.BusinessId,
                    start,
                    end,
                    request.IsFullDay,
                    request.Type,
                    callerId,
                    request.Reason);

                // Isletme yoneticisinin veya baska calisan adina yetkili bir
                // kullanicinin olusturdugu izin dogrudan onaylidir. Calisan kendi
                // adina olusturdugunda onay sarti ilgili bayraktan okunur.
                var actingForSelf = isSelf && !isManager;
                var requiresApproval = actingForSelf && employee.RequireApprovalForOwnLeave;
                timeOff.Submit(requiresApproval, callerId);

                await _timeOffRepository.AddAsync(timeOff, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(timeOff.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("İzin eklenirken bir hata oluştu.", ex.Message));
            }
        }

        /// <summary>
        /// Tam gün izin, gün sınırlarına genişletilir; saatlik izin verildiği gibi kalır.
        /// Bitiş dahil olduğundan tam gün izin seçilen son günün sonuna kadar sürer.
        /// </summary>
        internal static (DateTime Start, DateTime End) Normalize(DateTime start, DateTime end, bool isFullDay)
        {
            if (!isFullDay)
                return (start, end);

            return (start.Date, end.Date.AddDays(1).AddTicks(-1));
        }
    }
}
