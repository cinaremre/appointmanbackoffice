using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetTimeOffs
{
    public class GetTimeOffsQueryHandler
        : IRequestHandler<GetTimeOffsQuery, Result<List<EmployeeTimeOffDto>>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<EmployeeTimeOff> _timeOffRepository;
        private readonly ICurrentUserService _currentUser;

        public GetTimeOffsQueryHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IRepository<EmployeeTimeOff> timeOffRepository,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _timeOffRepository = timeOffRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<List<EmployeeTimeOffDto>>> Handle(
            GetTimeOffsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null || employee.IsDeleted)
                    return Result<List<EmployeeTimeOffDto>>.Failure(
                        Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<List<EmployeeTimeOffDto>>.Failure(
                        Error.NotFound("İşletme", employee.BusinessId.ToString()));

                // Yetki: yönetici (işletme sahibi/admin) veya çalışanın kendisi.
                var isManager = CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId);
                var isSelf = _currentUser.UserId.HasValue && employee.UserId == _currentUser.UserId.Value;

                if (!isManager && !isSelf)
                    return Result<List<EmployeeTimeOffDto>>.Failure(
                        Error.Unauthorized("Bu çalışanın izinlerini görüntüleme yetkiniz yok."));

                // Global soft-delete filtresi iptal/red kayıtlarını dışarıda bırakır.
                var timeOffs = await _timeOffRepository.FindAsync(
                    t => t.EmployeeId == request.EmployeeId && !t.IsDeleted,
                    cancellationToken);

                var filtered = timeOffs.AsEnumerable();

                if (request.StartDate.HasValue)
                {
                    var start = request.StartDate.Value.Date;
                    filtered = filtered.Where(t => t.EndDate >= start);
                }

                if (request.EndDate.HasValue)
                {
                    // Bitiş günü dahil: o gün başlayan izinler de listelenir.
                    var endExclusive = request.EndDate.Value.Date.AddDays(1);
                    filtered = filtered.Where(t => t.StartDate < endExclusive);
                }

                if (request.Status.HasValue)
                    filtered = filtered.Where(t => t.Status == request.Status.Value);

                var dtos = filtered
                    .OrderByDescending(t => t.StartDate)
                    .ThenBy(t => t.Id)
                    .Select(ToDto)
                    .ToList();

                return Result<List<EmployeeTimeOffDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<EmployeeTimeOffDto>>.Failure(
                    Error.Internal("İzinler getirilirken bir hata oluştu.", ex.Message));
            }
        }

        internal static EmployeeTimeOffDto ToDto(EmployeeTimeOff t) => new()
        {
            Id = t.Id,
            EmployeeId = t.EmployeeId,
            BusinessId = t.BusinessId,
            StartDate = t.StartDate,
            EndDate = t.EndDate,
            IsFullDay = t.IsFullDay,
            Type = t.Type,
            Reason = t.Reason,
            Status = t.Status,
            CreatedByUserId = t.CreatedByUserId,
            ApprovedBy = t.ApprovedBy,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt
        };
    }
}
