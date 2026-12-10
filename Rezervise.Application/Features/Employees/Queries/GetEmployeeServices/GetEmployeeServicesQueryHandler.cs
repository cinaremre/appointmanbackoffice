using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeeServices
{
    public class GetEmployeeServicesQueryHandler
        : IRequestHandler<GetEmployeeServicesQuery, Result<List<ServiceDto>>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<EmployeeService> _employeeServiceRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly ICurrentUserService _currentUser;

        public GetEmployeeServicesQueryHandler(
            IRepository<Employee> employeeRepository,
            IRepository<EmployeeService> employeeServiceRepository,
            IRepository<Business> businessRepository,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _employeeServiceRepository = employeeServiceRepository;
            _businessRepository = businessRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<List<ServiceDto>>> Handle(
            GetEmployeeServicesQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                    return Result<List<ServiceDto>>.Failure(Error.Unauthorized("Auth.Unauthorized"));

                var employee = await _employeeRepository.GetByIdWithIncludesAsync(
                    request.EmployeeId,
                    cancellationToken,
                    e => e.Business);

                if (employee is null || employee.IsDeleted)
                    return Result<List<ServiceDto>>.Failure(
                        Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                var business = employee.Business
                    ?? await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);

                if (business is null)
                    return Result<List<ServiceDto>>.Failure(
                        Error.NotFound("İşletme", employee.BusinessId.ToString()));

                // İşletme yöneticisi her çalışanı, normal çalışan yalnızca kendi
                // hizmet listesini görüntüleyebilir.
                var isManager = CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId);
                var isSelf = employee.UserId.HasValue && employee.UserId.Value == _currentUser.UserId.Value;

                if (!isManager && !isSelf)
                    return Result<List<ServiceDto>>.Failure(
                        Error.Forbidden("Yalnızca kendi hizmet listenizi görüntüleyebilirsiniz."));

                var links = await _employeeServiceRepository.FindWithIncludesAsync(
                    es => es.EmployeeId == employee.Id && !es.IsDeleted,
                    new[]
                    {
                        nameof(EmployeeService.Service),
                        "Service.ServiceCategory",
                        "Service.ServiceCategory.Translations",
                        "Service.Business"
                    },
                    cancellationToken);

                var services = links
                    .Select(es => es.Service)
                    .OfType<Service>()
                    .Where(s => !s.IsDeleted)
                    .DistinctBy(s => s.Id)
                    .OrderBy(s => s.Name)
                    .Select(s => new ServiceDto
                    {
                        Id = s.Id,
                        Name = s.Name,
                        Description = s.Description,
                        DurationInMinutes = s.DurationInMinutes,
                        ServiceCategoryId = s.ServiceCategoryId,
                        ServiceCategoryName = s.ServiceCategory?.GetName("tr"),
                        IsActive = s.IsActive,
                        BusinessId = s.BusinessId,
                        BusinessName = s.Business?.Name,
                        BusinessAddress = s.Business?.Address?.GetFullAddress(),
                        CreatedAt = s.CreatedAt
                    })
                    .ToList();

                return Result<List<ServiceDto>>.Success(services);
            }
            catch (Exception ex)
            {
                return Result<List<ServiceDto>>.Failure(
                    Error.Internal("Çalışanın hizmetleri getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
