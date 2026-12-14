using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Helpers;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;
using System.Linq.Expressions;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeesByBusiness
{
    public class GetEmployeesByBusinessQueryHandler : IRequestHandler<GetEmployeesByBusinessQuery, Result<List<EmployeeDto>>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly ICurrentUserService _currentUser;

        public GetEmployeesByBusinessQueryHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<List<EmployeeDto>>> Handle(GetEmployeesByBusinessQuery request, CancellationToken cancellationToken)
        {
            try
            {
                var business = await _businessRepository.GetByIdAsync(request.BusinessId, cancellationToken);
                if (business is null)
                    return Result<List<EmployeeDto>>.Failure(
                        Error.NotFound("İşletme", request.BusinessId.ToString()));

                // 1. Çalışan listesi yalnızca işletme yöneticisine veya yöneticinin
                //    açıkça "çalışanları listeleme" yetkisi verdiği çalışana açıktır.
                var isManagerOrAuthorized = await IsManagerOrAuthorizedListerAsync(
                    business, cancellationToken);
                if (!isManagerOrAuthorized)
                    return Result<List<EmployeeDto>>.Failure(
                        Error.Forbidden("Çalışan listesini görüntüleme yetkiniz yok."));

                Expression<Func<Employee, bool>> predicate = e => e.BusinessId == request.BusinessId && !e.IsDeleted;

                if (request.IsActive.HasValue)
                {
                    predicate = predicate.AndAlso(e => e.IsActive == request.IsActive.Value);
                }

                // Business navigasyonu yüklenmezse DTO'daki BusinessName her zaman null kalır.
                var employees = await _employeeRepository.FindWithIncludesAsync(
                    predicate,
                    new[] { nameof(Employee.Business) },
                    cancellationToken);

                var pagedEmployees = employees
                    .OrderBy(e => e.DisplayOrder)
                    .ThenBy(e => e.FirstName)
                    .Skip((request.PageNumber - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .ToList();

                var dtos = pagedEmployees.Select(e => new EmployeeDto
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
                }).ToList();

                return Result<List<EmployeeDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<EmployeeDto>>.Failure(
                    Error.Internal("Çalışanlar getirilirken bir hata oluştu.", ex.Message));
            }
        }

        /// <summary>
        /// Çağıranın işletme yöneticisi olup olmadığını veya çalışanın
        /// <see cref="Employee.CanListEmployees"/> yetkisini taşıyıp taşımadığını
        /// doğrular. Yönetici kontrolü platform admin rollerini de kapsar.
        /// </summary>
        private async Task<bool> IsManagerOrAuthorizedListerAsync(
            Business business,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                return false;

            if (CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                return true;

            var callers = await _employeeRepository.FindAsync(
                e => e.BusinessId == business.Id &&
                     e.UserId == _currentUser.UserId.Value &&
                     !e.IsDeleted,
                cancellationToken);

            var caller = callers.FirstOrDefault();
            return caller is not null && caller.CanListEmployees;
        }
    }
}