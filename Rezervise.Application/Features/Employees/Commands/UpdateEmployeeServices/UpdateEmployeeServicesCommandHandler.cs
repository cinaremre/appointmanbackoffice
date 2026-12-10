using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.UpdateEmployeeServices
{
    public class UpdateEmployeeServicesCommandHandler
        : IRequestHandler<UpdateEmployeeServicesCommand, Result<List<Guid>>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Service> _serviceRepository;
        private readonly IRepository<EmployeeService> _employeeServiceRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public UpdateEmployeeServicesCommandHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Service> serviceRepository,
            IRepository<EmployeeService> employeeServiceRepository,
            IRepository<Business> businessRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _serviceRepository = serviceRepository;
            _employeeServiceRepository = employeeServiceRepository;
            _businessRepository = businessRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<List<Guid>>> Handle(
            UpdateEmployeeServicesCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                    return Result<List<Guid>>.Failure(Error.Unauthorized("Auth.Unauthorized"));

                var employee = await _employeeRepository.GetByIdWithIncludesAsync(
                    request.EmployeeId,
                    cancellationToken,
                    e => e.Business,
                    e => e.EmployeeServices);

                if (employee is null || employee.IsDeleted)
                    return Result<List<Guid>>.Failure(
                        Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                var business = employee.Business
                    ?? await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);

                if (business is null)
                    return Result<List<Guid>>.Failure(
                        Error.NotFound("İşletme", employee.BusinessId.ToString()));

                // Bağ yönetimi yalnızca işletme sahibine (veya platform yöneticisine) aittir.
                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<List<Guid>>.Failure(
                        Error.Forbidden("Bu çalışanın hizmetlerini güncelleme yetkiniz yok."));

                var serviceIds = (request.ServiceIds ?? new List<Guid>())
                    .Where(id => id != Guid.Empty)
                    .Distinct()
                    .ToList();

                if (serviceIds.Count > 0)
                {
                    var services = await _serviceRepository.FindAsync(
                        s => serviceIds.Contains(s.Id) && !s.IsDeleted,
                        cancellationToken);

                    if (services.Count != serviceIds.Count)
                        return Result<List<Guid>>.Failure(
                            Error.NotFound("Hizmet", "İstenen hizmetlerden bazıları bulunamadı."));

                    // Hizmet ve çalışan aynı işletmeye ait olmalıdır.
                    if (services.Any(s => s.BusinessId != employee.BusinessId))
                        return Result<List<Guid>>.Failure(
                            Error.BusinessRule("Çalışan ve hizmet aynı işletmeye ait olmalıdır."));
                }

                var targetServiceIds = serviceIds.ToHashSet();

                // Soft-delete edilmiş eski bağlar da yüklenir; aksi halde aynı
                // (EmployeeId, ServiceId) çifti benzersiz indeksi ihlal eder.
                var existingLinks = await _employeeServiceRepository.FindIgnoringFiltersAsync(
                    es => es.EmployeeId == employee.Id,
                    cancellationToken);

                var linksByService = existingLinks
                    .GroupBy(es => es.ServiceId)
                    .ToDictionary(g => g.Key, g => g.First());

                // 1. Listede olmayan bağları kaldır.
                foreach (var link in existingLinks.Where(l => !targetServiceIds.Contains(l.ServiceId)))
                {
                    if (link.IsDeleted)
                        continue;

                    var collectionLink = employee.EmployeeServices
                        .FirstOrDefault(es => es.Id == link.Id);

                    if (collectionLink is not null)
                        employee.RemoveService(collectionLink);

                    await _employeeServiceRepository.DeleteAsync(link, cancellationToken);
                }

                // 2. Listede olup bağlı olmayan hizmetleri ekle.
                foreach (var serviceId in targetServiceIds)
                {
                    if (linksByService.TryGetValue(serviceId, out var existingLink))
                    {
                        if (existingLink.IsDeleted)
                        {
                            existingLink.Restore();
                            existingLink.Activate();
                            await _employeeServiceRepository.UpdateAsync(existingLink, cancellationToken);

                            if (!employee.EmployeeServices.Any(es => es.Id == existingLink.Id))
                                employee.AddService(existingLink);
                        }

                        continue;
                    }

                    var link = new EmployeeService(employee.Id, serviceId);
                    employee.AddService(link);
                    await _employeeServiceRepository.AddAsync(link, cancellationToken);
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<List<Guid>>.Success(serviceIds);
            }
            catch (DomainException ex)
            {
                return Result<List<Guid>>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<List<Guid>>.Failure(
                    Error.Internal("Çalışanın hizmetleri güncellenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
