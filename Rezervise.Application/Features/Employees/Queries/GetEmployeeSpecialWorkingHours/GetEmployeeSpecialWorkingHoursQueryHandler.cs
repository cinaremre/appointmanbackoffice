using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeeSpecialWorkingHours
{
    public class GetEmployeeSpecialWorkingHoursQueryHandler
        : IRequestHandler<GetEmployeeSpecialWorkingHoursQuery, Result<List<EmployeeSpecialWorkingHourDto>>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<EmployeeSpecialWorkingHour> _specialHourRepository;
        private readonly ICurrentUserService _currentUser;

        public GetEmployeeSpecialWorkingHoursQueryHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IRepository<EmployeeSpecialWorkingHour> specialHourRepository,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _specialHourRepository = specialHourRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<List<EmployeeSpecialWorkingHourDto>>> Handle(
            GetEmployeeSpecialWorkingHoursQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null || employee.IsDeleted)
                    return Result<List<EmployeeSpecialWorkingHourDto>>.Failure(
                        Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                // Yönetici ucundan gelen işletme kapsamı doğrulanır.
                if (request.BusinessId.HasValue && employee.BusinessId != request.BusinessId.Value)
                    return Result<List<EmployeeSpecialWorkingHourDto>>.Failure(
                        Error.Forbidden("Çalışan bu işletmenin kapsamında değil."));

                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<List<EmployeeSpecialWorkingHourDto>>.Failure(
                        Error.NotFound("İşletme", employee.BusinessId.ToString()));

                var isManager = CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId);
                var isSelf = _currentUser.UserId.HasValue && employee.UserId == _currentUser.UserId.Value;

                if (!isManager && !isSelf)
                    return Result<List<EmployeeSpecialWorkingHourDto>>.Failure(
                        Error.Unauthorized("Bu çalışanın özel çalışma saatlerini görüntüleme yetkiniz yok."));

                var items = await _specialHourRepository.FindAsync(
                    x => x.EmployeeId == request.EmployeeId && !x.IsDeleted,
                    cancellationToken);

                var filtered = items.AsEnumerable();

                if (request.StartDate.HasValue)
                    filtered = filtered.Where(x => x.Date >= request.StartDate.Value.Date);

                if (request.EndDate.HasValue)
                    filtered = filtered.Where(x => x.Date <= request.EndDate.Value.Date);

                var dtos = filtered
                    .OrderBy(x => x.Date)
                    .Select(x => new EmployeeSpecialWorkingHourDto
                    {
                        Id = x.Id,
                        EmployeeId = x.EmployeeId,
                        Date = x.Date,
                        StartTime = x.StartTime,
                        EndTime = x.EndTime,
                        BreakStartTime = x.BreakStartTime,
                        BreakEndTime = x.BreakEndTime,
                        IsClosed = x.IsClosed,
                        Status = x.Status,
                        ApprovedBy = x.ApprovedBy
                    })
                    .ToList();

                return Result<List<EmployeeSpecialWorkingHourDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<EmployeeSpecialWorkingHourDto>>.Failure(
                    Error.Internal("Özel çalışma saatleri getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
