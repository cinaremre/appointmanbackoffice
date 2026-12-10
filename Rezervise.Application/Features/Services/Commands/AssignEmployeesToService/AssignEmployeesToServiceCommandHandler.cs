using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Services.Commands.AssignEmployeesToService
{
    public class AssignEmployeesToServiceCommandHandler
        : IRequestHandler<AssignEmployeesToServiceCommand, Result<List<Guid>>>
    {
        private readonly IRepository<Service> _serviceRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<EmployeeService> _employeeServiceRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public AssignEmployeesToServiceCommandHandler(
            IRepository<Service> serviceRepository,
            IRepository<Employee> employeeRepository,
            IRepository<EmployeeService> employeeServiceRepository,
            IRepository<Business> businessRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _serviceRepository = serviceRepository;
            _employeeRepository = employeeRepository;
            _employeeServiceRepository = employeeServiceRepository;
            _businessRepository = businessRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<List<Guid>>> Handle(
            AssignEmployeesToServiceCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                    return Result<List<Guid>>.Failure(Error.Unauthorized("Auth.Unauthorized"));

                var service = await _serviceRepository.GetByIdAsync(request.ServiceId, cancellationToken);
                if (service is null || service.IsDeleted)
                    return Result<List<Guid>>.Failure(
                        Error.NotFound("Hizmet", request.ServiceId.ToString()));

                var business = await _businessRepository.GetByIdAsync(service.BusinessId, cancellationToken);
                if (business is null)
                    return Result<List<Guid>>.Failure(
                        Error.NotFound("İşletme", service.BusinessId.ToString()));

                // Bağ yönetimi yalnızca işletme sahibine (veya platform yöneticisine) aittir.
                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<List<Guid>>.Failure(
                        Error.Forbidden("Bu hizmete çalışan bağlama yetkiniz yok."));

                var employeeIds = (request.EmployeeIds ?? new List<Guid>())
                    .Where(id => id != Guid.Empty)
                    .Distinct()
                    .ToList();

                if (employeeIds.Count == 0)
                    return Result<List<Guid>>.Failure(
                        Error.Validation("En az bir çalışan seçilmelidir."));

                var employees = await _employeeRepository.FindWithIncludesAsync(
                    e => employeeIds.Contains(e.Id) && !e.IsDeleted,
                    new[] { nameof(Employee.EmployeeServices) },
                    cancellationToken);

                if (employees.Count != employeeIds.Count)
                    return Result<List<Guid>>.Failure(
                        Error.NotFound("Çalışan", "İstenen çalışanlardan bazıları bulunamadı."));

                // Çalışan ve hizmet aynı işletmeye ait olmalıdır.
                if (employees.Any(e => e.BusinessId != service.BusinessId))
                    return Result<List<Guid>>.Failure(
                        Error.BusinessRule("Çalışan ve hizmet aynı işletmeye ait olmalıdır."));

                // Soft-delete edilmiş eski bağlar da dikkate alınır; aksi halde
                // (EmployeeId, ServiceId) benzersiz indeksi ihlal edilir.
                var existingLinks = await _employeeServiceRepository.FindIgnoringFiltersAsync(
                    es => es.ServiceId == service.Id && employeeIds.Contains(es.EmployeeId),
                    cancellationToken);

                var linksByEmployee = existingLinks
                    .GroupBy(es => es.EmployeeId)
                    .ToDictionary(g => g.Key, g => g.First());

                foreach (var employee in employees)
                {
                    if (linksByEmployee.TryGetValue(employee.Id, out var existingLink))
                    {
                        if (existingLink.IsDeleted)
                        {
                            existingLink.Restore();
                            existingLink.Activate();
                            await _employeeServiceRepository.UpdateAsync(existingLink, cancellationToken);

                            if (!employee.EmployeeServices.Any(es => es.Id == existingLink.Id))
                                employee.AddService(existingLink);
                        }

                        // Aynı çift zaten varsa ikinci kayıt yazılmaz; başarı döner.
                        continue;
                    }

                    var link = new EmployeeService(employee.Id, service.Id);
                    employee.AddService(link);
                    await _employeeServiceRepository.AddAsync(link, cancellationToken);
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<List<Guid>>.Success(employeeIds);
            }
            catch (DomainException ex)
            {
                return Result<List<Guid>>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<List<Guid>>.Failure(
                    Error.Internal("Hizmete çalışan bağlanırken bir hata oluştu.", ex.Message));
            }
        }
    }
}
