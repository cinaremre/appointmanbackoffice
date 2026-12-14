using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Services.Queries.GetServiceEmployees
{
    public class GetServiceEmployeesQueryHandler
        : IRequestHandler<GetServiceEmployeesQuery, Result<List<EmployeeDto>>>
    {
        private readonly IRepository<Service> _serviceRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<EmployeeService> _employeeServiceRepository;
        private readonly ICurrentUserService _currentUser;

        public GetServiceEmployeesQueryHandler(
            IRepository<Service> serviceRepository,
            IRepository<Business> businessRepository,
            IRepository<EmployeeService> employeeServiceRepository,
            ICurrentUserService currentUser)
        {
            _serviceRepository = serviceRepository;
            _businessRepository = businessRepository;
            _employeeServiceRepository = employeeServiceRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<List<EmployeeDto>>> Handle(
            GetServiceEmployeesQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                    return Result<List<EmployeeDto>>.Failure(Error.Unauthorized("Auth.Unauthorized"));

                var service = await _serviceRepository.GetByIdAsync(request.ServiceId, cancellationToken);
                if (service is null || service.IsDeleted)
                    return Result<List<EmployeeDto>>.Failure(
                        Error.NotFound("Hizmet", request.ServiceId.ToString()));

                var business = await _businessRepository.GetByIdAsync(service.BusinessId, cancellationToken);
                if (business is null)
                    return Result<List<EmployeeDto>>.Failure(
                        Error.NotFound("İşletme", service.BusinessId.ToString()));

                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<List<EmployeeDto>>.Failure(
                        Error.Forbidden("Bu hizmetin çalışanlarını görüntüleme yetkiniz yok."));

                var links = await _employeeServiceRepository.FindWithIncludesAsync(
                    es => es.ServiceId == service.Id && !es.IsDeleted,
                    new[]
                    {
                        nameof(EmployeeService.Employee),
                        "Employee.Business"
                    },
                    cancellationToken);

                var employees = links
                    .Select(es => es.Employee)
                    .OfType<Employee>()
                    .Where(e => !e.IsDeleted)
                    .DistinctBy(e => e.Id)
                    .OrderBy(e => e.DisplayOrder)
                    .ThenBy(e => e.FirstName)
                    .Select(e => new EmployeeDto
                    {
                        Id = e.Id,
                        FirstName = e.FirstName,
                        LastName = e.LastName,
                        Title = e.Title,
                        Bio = e.Bio,
                        ProfilePictureUrl = e.ProfilePictureUrl,
                        PhoneNumber = e.PhoneNumber.Value,
                        Email = e.Email?.Value,
                        BusinessId = e.BusinessId,
                        BusinessName = e.Business?.Name,
                        IsActive = e.IsActive,
                        IsAvailableForBooking = e.IsAvailableForBooking,
                        DeactivatedAt = e.DeactivatedAt,
                        DisplayOrder = e.DisplayOrder,
                        CanListEmployees = e.CanListEmployees,
                        CanManageOwnWorkingHours = e.CanManageOwnWorkingHours,
                        CanManageOwnTimeOffs = e.CanManageOwnTimeOffs,
                        CanManageOwnSpecialWorkingHours = e.CanManageOwnSpecialWorkingHours,
                        SpecialWorkingHourApprovalRequired = e.SpecialWorkingHourApprovalRequired,
                        CreatedAt = e.CreatedAt,
                        FullName = e.GetFullName(),
                        DisplayName = e.GetDisplayName()
                    })
                    .ToList();

                return Result<List<EmployeeDto>>.Success(employees);
            }
            catch (Exception ex)
            {
                return Result<List<EmployeeDto>>.Failure(
                    Error.Internal("Hizmete bağlı çalışanlar getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
