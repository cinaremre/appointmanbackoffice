using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using Rezervise.Domain.ValueObjects;
using MediatR;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Rezervise.Application.Features.Employees.Commands.UpdateEmployeeAccount
{
    public class UpdateEmployeeAccountCommandHandler
        : IRequestHandler<UpdateEmployeeAccountCommand, Result<Guid>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public UpdateEmployeeAccountCommandHandler(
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

        public async Task<Result<Guid>> Handle(UpdateEmployeeAccountCommand request, CancellationToken cancellationToken)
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
                    return Result<Guid>.Failure(Error.Unauthorized("Bu çalışanın hesabını güncelleme yetkiniz yok."));

                // 3. Hesap yoksa güncellenecek bir şey yok.
                if (!employee.UserId.HasValue)
                    return Result<Guid>.Failure(Error.Conflict("Bu çalışanın kullanıcı hesabı yok."));

                var user = await _userRepository.GetByIdAsync(employee.UserId.Value, cancellationToken);
                if (user is null)
                    return Result<Guid>.Failure(Error.NotFound("Kullanıcı", employee.UserId.Value.ToString()));

                // 4. Kullanıcı adı (e-posta) güncellemesi — benzersiz olmalı.
                if (!string.IsNullOrWhiteSpace(request.Email))
                {
                    var newEmail = new Email(request.Email);
                    if (!string.Equals(user.Email, newEmail.Value, StringComparison.OrdinalIgnoreCase))
                    {
                        var existing = await _userRepository.FindAsync(
                            u => u.Email == newEmail && u.Id != user.Id && !u.IsDeleted,
                            cancellationToken);

                        if (existing.Any())
                            return Result<Guid>.Failure(Error.Conflict("User.EmailTaken"));

                        user.ChangeEmail(newEmail);
                        // Yönetici tarafından atanan hesap doğrulanmış kabul edilir.
                        user.VerifyEmail();
                    }
                }

                // 5. Şifre güncellemesi.
                if (!string.IsNullOrWhiteSpace(request.Password))
                    user.ChangePassword(BCryptNet.HashPassword(request.Password));

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(employee.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Çalışan hesabı güncellenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
