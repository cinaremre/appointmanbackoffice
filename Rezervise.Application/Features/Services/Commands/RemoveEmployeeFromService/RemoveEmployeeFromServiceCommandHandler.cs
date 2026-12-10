using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Services.Commands.RemoveEmployeeFromService
{
    public class RemoveEmployeeFromServiceCommandHandler
        : IRequestHandler<RemoveEmployeeFromServiceCommand, Result<Guid>>
    {
        private readonly IRepository<Service> _serviceRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<EmployeeService> _employeeServiceRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RemoveEmployeeFromServiceCommandHandler(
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

        public async Task<Result<Guid>> Handle(
            RemoveEmployeeFromServiceCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized("Auth.Unauthorized"));

                var service = await _serviceRepository.GetByIdAsync(request.ServiceId, cancellationToken);
                if (service is null || service.IsDeleted)
                    return Result<Guid>.Failure(
                        Error.NotFound("Hizmet", request.ServiceId.ToString()));

                var employee = await _employeeRepository.GetByIdWithIncludesAsync(
                    request.EmployeeId,
                    cancellationToken,
                    e => e.EmployeeServices);

                if (employee is null || employee.IsDeleted)
                    return Result<Guid>.Failure(
                        Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(
                        Error.NotFound("İşletme", employee.BusinessId.ToString()));

                // Bağ yönetimi yalnızca işletme sahibine (veya platform yöneticisine) aittir.
                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(
                        Error.Forbidden("Bu hizmetin çalışan bağlantısını kaldırma yetkiniz yok."));

                if (employee.BusinessId != service.BusinessId)
                    return Result<Guid>.Failure(
                        Error.BusinessRule("Çalışan ve hizmet aynı işletmeye ait olmalıdır."));

                var links = await _employeeServiceRepository.FindIgnoringFiltersAsync(
                    es => es.ServiceId == service.Id && es.EmployeeId == employee.Id,
                    cancellationToken);

                var link = links.FirstOrDefault();
                if (link is null || link.IsDeleted)
                {
                    // Bağ zaten yoksa işlem idempotent olarak başarılı döner.
                    return Result<Guid>.Success(employee.Id);
                }

                if (employee.EmployeeServices.Contains(link))
                    employee.RemoveService(link);

                await _employeeServiceRepository.DeleteAsync(link, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(employee.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(
                    Error.Internal("Hizmet çalışan bağlantısı kaldırılırken bir hata oluştu.", ex.Message));
            }
        }
    }
}
