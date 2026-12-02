using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.RemoveEmployeeAccount
{
    public class RemoveEmployeeAccountCommandHandler
        : IRequestHandler<RemoveEmployeeAccountCommand, Result<Guid>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RemoveEmployeeAccountCommandHandler(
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

        public async Task<Result<Guid>> Handle(RemoveEmployeeAccountCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Çalışan kontrolü
                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null)
                    return Result<Guid>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                // 2. İşletme + yetki: yalnızca işletme yöneticisi.
                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", employee.BusinessId.ToString()));

                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(Error.Unauthorized("Bu çalışanın hesabını kaldırma yetkiniz yok."));

                // 3. Hesap yoksa yapılacak bir şey yok.
                if (!employee.UserId.HasValue)
                    return Result<Guid>.Failure(Error.Conflict("Bu çalışanın kullanıcı hesabı yok."));

                // 4. İşletme sahibinin kendi hesabı kaldırılamaz.
                if (employee.UserId.Value == business.OwnerId)
                    return Result<Guid>.Failure(Error.Conflict("İşletme sahibinin hesabı kaldırılamaz."));

                var userId = employee.UserId.Value;
                var user = await _userRepository.GetByIdAsync(userId, cancellationToken);

                // 5. Bağlantıyı kaldır ve hesabı devre dışı bırak (çalışan kaydı korunur).
                employee.UnlinkFromUser();

                if (user is not null)
                    user.DeactivateAccount("Çalışan hesabı kaldırıldı", _currentUser.UserId?.ToString());

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(employee.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Çalışan hesabı kaldırılırken bir hata oluştu.", ex.Message));
            }
        }
    }
}
