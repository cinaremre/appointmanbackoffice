using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Helpers;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.LinkEmployeeAccount
{
    public class LinkEmployeeAccountCommandHandler : IRequestHandler<LinkEmployeeAccountCommand, Result<Guid>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public LinkEmployeeAccountCommandHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IRepository<User> userRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<Guid>> Handle(LinkEmployeeAccountCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Çalışan kontrolü
                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null)
                    return Result<Guid>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                // 2. İşletme kontrolü + yetki
                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", employee.BusinessId.ToString()));

                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(Error.Unauthorized("Bu çalışana hesap ekleme yetkiniz yok."));

                // 3. Zaten hesabı olan çalışana tekrar hesap açılamaz.
                if (employee.UserId.HasValue)
                    return Result<Guid>.Failure(Error.Conflict("Bu çalışanın zaten bir kullanıcı hesabı var."));

                // 4. Hesabı oluştur ve bağla
                var accountResult = await EmployeeAccountHelper.CreateAccountAsync(
                    _userRepository,
                    employee.FirstName,
                    employee.LastName,
                    request.Email,
                    employee.PhoneNumber.Value,
                    request.Password,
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

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(employee.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Çalışan hesabı eklenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
