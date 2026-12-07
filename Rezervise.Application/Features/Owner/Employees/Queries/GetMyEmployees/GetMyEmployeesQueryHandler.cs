using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Owner.Employees.Queries.GetMyEmployees
{
    /// <summary>
    /// İşletme sahibinin çalışan listesi. Sahiplik OwnerScope ile
    /// doğrulanır; liste yalnızca istenen işletmenin çalışanlarını döner.
    /// </summary>
    public class GetMyEmployeesQueryHandler
        : IRequestHandler<GetMyEmployeesQuery, Result<AdminPagedResult<OwnerEmployeeListItemDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly ICurrentUserService _currentUser;

        public GetMyEmployeesQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<Employee> employeeRepository,
            ICurrentUserService currentUser)
        {
            _businessRepository = businessRepository;
            _employeeRepository = employeeRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<AdminPagedResult<OwnerEmployeeListItemDto>>> Handle(
            GetMyEmployeesQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                // 1. Sahiplik: işletme JWT sahibine ait olmalı.
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<AdminPagedResult<OwnerEmployeeListItemDto>>.Failure(owned.Error!);

                // 2. Sayfalama kuralları.
                var page = AdminPaging.NormalizePage(request.Page);
                var pageSize = AdminPaging.ClampPageSize(request.PageSize);

                // 3. İşletmenin silinmemiş çalışanları.
                var employees = await _employeeRepository.FindAsync(
                    e => e.BusinessId == request.BusinessId && !e.IsDeleted,
                    cancellationToken);

                // 4. Kararlı sıralama: önce görüntüleme sırası, sonra ad.
                var ordered = employees
                    .OrderBy(e => e.DisplayOrder)
                    .ThenBy(e => e.LastName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(e => e.FirstName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(e => e.Id)
                    .ToList();

                var items = ordered
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(e => new OwnerEmployeeListItemDto
                    {
                        Id = e.Id,
                        FirstName = e.FirstName,
                        LastName = e.LastName,
                        Title = e.Title,
                        PhoneNumber = e.PhoneNumber?.Value ?? string.Empty,
                        Email = e.Email?.Value,
                        IsActive = e.IsActive,
                        CanListEmployees = e.CanListEmployees,
                        CanManageOwnWorkingHours = e.CanManageOwnWorkingHours,
                        CanManageOwnTimeOffs = e.CanManageOwnTimeOffs,
                        CanManageOwnSpecialWorkingHours = e.CanManageOwnSpecialWorkingHours,
                        SpecialWorkingHourApprovalRequired = e.SpecialWorkingHourApprovalRequired,
                        CanCreateEmployee = e.CanCreateEmployee,
                        CanCreateEmployeeAccount = e.CanCreateEmployeeAccount,
                        CanEditAllWorkingHours = e.CanEditAllWorkingHours,
                        CanAddLeaveForOthers = e.CanAddLeaveForOthers,
                        CanEditOthersLeaves = e.CanEditOthersLeaves,
                        CanEditOwnLeaves = e.CanEditOwnLeaves,
                        CanEditOthersSpecialHours = e.CanEditOthersSpecialHours,
                        RequireApprovalForOwnLeave = e.RequireApprovalForOwnLeave
                    })
                    .ToList();

                return Result<AdminPagedResult<OwnerEmployeeListItemDto>>.Success(
                    new AdminPagedResult<OwnerEmployeeListItemDto>
                    {
                        Items = items,
                        Page = page,
                        PageSize = pageSize,
                        TotalCount = ordered.Count
                    });
            }
            catch (Exception ex)
            {
                return Result<AdminPagedResult<OwnerEmployeeListItemDto>>.Failure(
                    Error.Internal("Çalışan listesi getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
