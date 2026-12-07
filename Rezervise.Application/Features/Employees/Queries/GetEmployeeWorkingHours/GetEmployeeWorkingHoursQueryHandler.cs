using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeeWorkingHours
{
    public class GetEmployeeWorkingHoursQueryHandler
        : IRequestHandler<GetEmployeeWorkingHoursQuery, Result<List<EmployeeWorkingHourDto>>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly ICurrentUserService _currentUser;

        public GetEmployeeWorkingHoursQueryHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<List<EmployeeWorkingHourDto>>> Handle(
            GetEmployeeWorkingHoursQuery request,
            CancellationToken cancellationToken)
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
                    return Result<List<EmployeeWorkingHourDto>>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                // 1b. Yönetici ucundan gelen işletme kapsamı doğrulanır.
                if (request.BusinessId.HasValue && employee.BusinessId != request.BusinessId.Value)
                    return Result<List<EmployeeWorkingHourDto>>.Failure(
                        Error.Forbidden("Çalışan bu işletmenin kapsamında değil."));

                // 2. İşletme (sahip/izni için).
                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<List<EmployeeWorkingHourDto>>.Failure(Error.NotFound("İşletme", employee.BusinessId.ToString()));

                // 3. Yetki: yönetici (işletme sahibi/admin) veya çalışanın kendisi.
                var isManager = CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId);
                var isSelf = _currentUser.UserId.HasValue && employee.UserId == _currentUser.UserId.Value;

                if (!isManager && !isSelf)
                    return Result<List<EmployeeWorkingHourDto>>.Failure(
                        Error.Unauthorized("Bu çalışanın çalışma saatlerini görüntüleme yetkiniz yok."));

                // 4. DTO'ya dönüştür (güne göre sıralı).
                var dtos = employee.WorkingHours
                    .OrderBy(w => w.DayOfWeek)
                    .Select(w => new EmployeeWorkingHourDto
                    {
                        Id = w.Id,
                        EmployeeId = w.EmployeeId,
                        DayOfWeek = w.DayOfWeek,
                        StartTime = w.StartTime,
                        EndTime = w.EndTime,
                        BreakStartTime = w.BreakStartTime,
                        BreakEndTime = w.BreakEndTime,
                        IsClosed = w.IsClosed,
                        DayName = GetDayName(w.DayOfWeek)
                    })
                    .ToList();

                return Result<List<EmployeeWorkingHourDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<EmployeeWorkingHourDto>>.Failure(
                    Error.Internal("Çalışan çalışma saatleri getirilirken bir hata oluştu.", ex.Message));
            }
        }

        private static string GetDayName(DayOfWeek day) => day switch
        {
            DayOfWeek.Monday => "Pazartesi",
            DayOfWeek.Tuesday => "Salı",
            DayOfWeek.Wednesday => "Çarşamba",
            DayOfWeek.Thursday => "Perşembe",
            DayOfWeek.Friday => "Cuma",
            DayOfWeek.Saturday => "Cumartesi",
            DayOfWeek.Sunday => "Pazar",
            _ => day.ToString()
        };
    }
}
