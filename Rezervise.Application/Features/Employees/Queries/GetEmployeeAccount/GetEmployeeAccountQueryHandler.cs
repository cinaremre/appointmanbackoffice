using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeeAccount
{
    public class GetEmployeeAccountQueryHandler
        : IRequestHandler<GetEmployeeAccountQuery, Result<EmployeeAccountDto>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<User> _userRepository;
        private readonly ICurrentUserService _currentUser;

        public GetEmployeeAccountQueryHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IRepository<User> userRepository,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _userRepository = userRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<EmployeeAccountDto>> Handle(
            GetEmployeeAccountQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null)
                    return Result<EmployeeAccountDto>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<EmployeeAccountDto>.Failure(Error.NotFound("İşletme", employee.BusinessId.ToString()));

                // Yetki: yönetici veya çalışanın kendisi.
                var isManager = CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId);
                var isSelf = _currentUser.UserId.HasValue && employee.UserId == _currentUser.UserId.Value;

                if (!isManager && !isSelf)
                    return Result<EmployeeAccountDto>.Failure(
                        Error.Unauthorized("Bu çalışanın hesap bilgilerini görüntüleme yetkiniz yok."));

                if (!employee.UserId.HasValue)
                {
                    return Result<EmployeeAccountDto>.Success(new EmployeeAccountDto
                    {
                        EmployeeId = employee.Id,
                        IsLinked = false,
                        Email = employee.Email?.Value,
                        PhoneNumber = employee.PhoneNumber.Value
                    });
                }

                var user = await _userRepository.GetByIdAsync(employee.UserId.Value, cancellationToken);

                return Result<EmployeeAccountDto>.Success(new EmployeeAccountDto
                {
                    EmployeeId = employee.Id,
                    IsLinked = true,
                    UserId = employee.UserId,
                    Email = user?.Email,
                    PhoneNumber = user?.PhoneNumber.Value ?? employee.PhoneNumber.Value,
                    Role = user?.Role,
                    AccountStatus = user?.AccountStatus,
                    CreatedAt = user?.CreatedAt
                });
            }
            catch (Exception ex)
            {
                return Result<EmployeeAccountDto>.Failure(
                    Error.Internal("Çalışan hesap bilgileri getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
