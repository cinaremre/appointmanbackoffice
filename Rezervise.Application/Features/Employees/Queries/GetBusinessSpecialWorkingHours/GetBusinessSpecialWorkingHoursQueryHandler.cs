using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetBusinessSpecialWorkingHours
{
    public class GetBusinessSpecialWorkingHoursQueryHandler
        : IRequestHandler<GetBusinessSpecialWorkingHoursQuery, Result<List<BusinessSpecialWorkingHourDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<EmployeeSpecialWorkingHour> _specialHourRepository;
        private readonly ICurrentUserService _currentUser;

        public GetBusinessSpecialWorkingHoursQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<Employee> employeeRepository,
            IRepository<EmployeeSpecialWorkingHour> specialHourRepository,
            ICurrentUserService currentUser)
        {
            _businessRepository = businessRepository;
            _employeeRepository = employeeRepository;
            _specialHourRepository = specialHourRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<List<BusinessSpecialWorkingHourDto>>> Handle(
            GetBusinessSpecialWorkingHoursQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                    return Result<List<BusinessSpecialWorkingHourDto>>.Failure(
                        Error.Unauthorized("Auth.Unauthorized"));

                var business = await _businessRepository.GetByIdAsync(
                    request.BusinessId, cancellationToken);
                if (business is null)
                    return Result<List<BusinessSpecialWorkingHourDto>>.Failure(
                        Error.NotFound("İşletme", request.BusinessId.ToString()));

                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<List<BusinessSpecialWorkingHourDto>>.Failure(
                        Error.Forbidden("Bu işletmenin özel çalışma saatlerini görüntüleme yetkiniz yok."));

                var employees = await _employeeRepository.FindAsync(
                    e => e.BusinessId == request.BusinessId && !e.IsDeleted,
                    cancellationToken);

                var employeeIds = employees.Select(e => e.Id).ToList();
                if (employeeIds.Count == 0)
                    return Result<List<BusinessSpecialWorkingHourDto>>.Success(
                        new List<BusinessSpecialWorkingHourDto>());

                var names = employees.ToDictionary(e => e.Id, e => e.GetFullName());

                var items = await _specialHourRepository.FindAsync(
                    x => employeeIds.Contains(x.EmployeeId) && !x.IsDeleted,
                    cancellationToken);

                var filtered = items.AsEnumerable();

                if (request.StartDate.HasValue)
                    filtered = filtered.Where(x => x.Date >= request.StartDate.Value.Date);

                if (request.EndDate.HasValue)
                    filtered = filtered.Where(x => x.Date <= request.EndDate.Value.Date);

                var dtos = filtered
                    .OrderBy(x => x.Date)
                    .ThenBy(x => names.TryGetValue(x.EmployeeId, out var name) ? name : string.Empty)
                    .ThenBy(x => x.Id)
                    .Select(x => new BusinessSpecialWorkingHourDto
                    {
                        Id = x.Id,
                        EmployeeId = x.EmployeeId,
                        EmployeeName = names.TryGetValue(x.EmployeeId, out var name) ? name : string.Empty,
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

                return Result<List<BusinessSpecialWorkingHourDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<BusinessSpecialWorkingHourDto>>.Failure(
                    Error.Internal("Özel çalışma saatleri getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
