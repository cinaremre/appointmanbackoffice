using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Helpers;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using Rezervise.Domain.ValueObjects;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.CreateEmployee
{
    public class CreateEmployeeCommandHandler : IRequestHandler<CreateEmployeeCommand, Result<Guid>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly ISubscriptionPricingService? _pricing;
        private readonly IDateTimeService? _dateTime;

        public CreateEmployeeCommandHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IRepository<User> userRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            ISubscriptionPricingService? pricing = null,
            IDateTimeService? dateTime = null)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _pricing = pricing;
            _dateTime = dateTime;
        }

        public async Task<Result<Guid>> Handle(CreateEmployeeCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. İşletme kontrolü (çalışma saatleri kopyalama için yüklenir).
                var businesses = await _businessRepository.FindWithIncludesAsync(
                    b => b.Id == request.BusinessId && !b.IsDeleted,
                    new[] { nameof(Business.WorkingHours) },
                    cancellationToken);

                var business = businesses.FirstOrDefault();
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", request.BusinessId.ToString()));

                // 2. Yetki kontrolü: gövde OwnerId'si değil, JWT kimliği esas alınır.
                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(Error.Unauthorized("Bu işletmeye çalışan ekleme yetkiniz yok."));

                // 3. Personel limiti: pakette tanımlı aktif personel sayısına
                //    ulaşıldıysa yeni kayıt açılamaz. Sahip de sayıya dahildir.
                if (_pricing is not null)
                {
                    var now = _dateTime?.UtcNow ?? DateTime.UtcNow;
                    var limit = await _pricing.GetEmployeeLimitAsync(
                        request.BusinessId, now, cancellationToken);

                    if (limit is not null && limit.IsLimitReached)
                    {
                        return Result<Guid>.Failure(new Error(
                            "EMPLOYEE_LIMIT_EXCEEDED",
                            $"Personel limiti doldu ({limit.ActiveEmployeeCount}/{limit.MaxEmployeeCount}). "
                                + "Yeni personel eklemek için üst pakete geçin.",
                            $"PlanId={limit.PlanId}; Plan={limit.PlanName}; "
                                + $"Max={limit.MaxEmployeeCount}; Active={limit.ActiveEmployeeCount}")
                        {
                            Key = "EMPLOYEE_LIMIT_EXCEEDED"
                        });
                    }
                }

                // 4. Aynı isimde aktif çalışan var mi? Ayrılmış personel yeni
                //    kayıt açmayı engellemez; yeniden işe alım yeni kayıttır.
                var existingEmployees = await _employeeRepository.FindAsync(
                    e => e.BusinessId == request.BusinessId &&
                         e.FirstName == request.FirstName &&
                         e.LastName == request.LastName &&
                         e.IsActive &&
                         !e.IsDeleted,
                    cancellationToken);

                if (existingEmployees.Any())
                    return Result<Guid>.Failure(Error.Conflict("Bu isimde bir çalışan zaten mevcut."));

                // 5. Telefon numarası oluştur
                var phoneNumber = new PhoneNumber(request.PhoneNumber);

                // 6. Çalışan oluştur
                var employee = new Employee(
                    request.FirstName,
                    request.LastName,
                    phoneNumber,
                    request.BusinessId);

                if (!string.IsNullOrEmpty(request.Title))
                    employee.SetTitle(request.Title);

                if (!string.IsNullOrEmpty(request.Bio))
                    employee.SetBio(request.Bio);

                if (!string.IsNullOrEmpty(request.ProfilePictureUrl))
                    employee.SetProfilePicture(request.ProfilePictureUrl);

                if (!string.IsNullOrEmpty(request.Email))
                    employee.SetEmail(new Email(request.Email));

                employee.SetDisplayOrder(request.DisplayOrder);

                // 7. İsteğe bağlı kullanıcı hesabı ("Hesap Oluştur").
                if (request.CreateAccount)
                {
                    var accountResult = await EmployeeAccountHelper.CreateAccountAsync(
                        _userRepository,
                        request.FirstName,
                        request.LastName,
                        request.AccountEmail!,
                        request.PhoneNumber,
                        request.Password!,
                        cancellationToken);

                    if (accountResult.IsFailure)
                        return Result<Guid>.Failure(accountResult.Error!);

                    // Kural: aynı kullanıcı hesabı birden fazla çalışana bağlanamaz.
                    var alreadyLinked = await _employeeRepository.FindAsync(
                        e => e.UserId == accountResult.Value!.Id && e.Id != employee.Id && !e.IsDeleted,
                        cancellationToken);

                    if (alreadyLinked.Any())
                        return Result<Guid>.Failure(Error.Conflict("Bu kullanıcı hesabı başka bir çalışana bağlı."));

                    employee.LinkToUser(accountResult.Value!);
                }

                // 8. Çalışma saatleri: verilen veri yoksa işletme saatleri kopyalanır.
                var workingHourInputs = request.WorkingHours;
                var useProvidedHours = workingHourInputs is { Count: > 0 };

                if (useProvidedHours)
                {
                    foreach (var input in workingHourInputs!)
                        AddEmployeeWorkingHour(employee, input.DayOfWeek, input.StartTime, input.EndTime, input.IsClosed, input.BreakStartTime, input.BreakEndTime);
                }
                else
                {
                    foreach (var businessHour in business.WorkingHours)
                        AddEmployeeWorkingHour(employee, businessHour.DayOfWeek, businessHour.StartTime, businessHour.EndTime, businessHour.IsClosed, null, null);
                }

                // 9. Kaydet
                await _employeeRepository.AddAsync(employee, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(employee.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Çalışan oluşturulurken bir hata oluştu.", ex.Message));
            }
        }

        private static void AddEmployeeWorkingHour(
            Employee employee,
            DayOfWeek day,
            TimeSpan start,
            TimeSpan end,
            bool isClosed,
            TimeSpan? breakStart,
            TimeSpan? breakEnd)
        {
            var workingHour = new EmployeeWorkingHour(employee.Id, day, start, end);
            if (isClosed)
                workingHour.Close();
            if (breakStart.HasValue && breakEnd.HasValue)
                workingHour.SetBreakTime(breakStart, breakEnd);

            employee.AddWorkingHour(workingHour);
        }
    }
}
