using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Owner.Employees.Queries.GetMyEmployees
{
    /// <summary>
    /// İşletme sahibinin kendi çalışan listesi. Sahiplik handler'da
    /// doğrulanır.
    /// </summary>
    public class GetMyEmployeesQuery : IRequest<Result<AdminPagedResult<OwnerEmployeeListItemDto>>>
    {
        public Guid BusinessId { get; set; }

        /// <summary>1 tabanlı sayfa numarası.</summary>
        public int Page { get; set; } = 1;

        /// <summary>Sayfa boyutu; handler en fazla 200'e sınırlar.</summary>
        public int PageSize { get; set; } = 50;
    }

    /// <summary>Owner çalışan liste satırı.</summary>
    public class OwnerEmployeeListItemDto
    {
        public Guid Id { get; init; }

        public string FirstName { get; init; } = string.Empty;

        public string LastName { get; init; } = string.Empty;

        public string? Title { get; init; }

        public string PhoneNumber { get; init; } = string.Empty;

        public string? Email { get; init; }

        public bool IsActive { get; init; }

        // Self-servis yetkileri (yönetici tarafından verilir/iptal edilir).
        public bool CanListEmployees { get; init; }

        public bool CanManageOwnWorkingHours { get; init; }

        public bool CanManageOwnTimeOffs { get; init; }

        public bool CanManageOwnSpecialWorkingHours { get; init; }

        public bool SpecialWorkingHourApprovalRequired { get; init; }

        // Genisletilmis yetki matrisi (isletme yoneticisi tarafindan verilir).
        public bool CanCreateEmployee { get; init; }

        public bool CanCreateEmployeeAccount { get; init; }

        public bool CanEditAllWorkingHours { get; init; }

        public bool CanAddLeaveForOthers { get; init; }

        public bool CanEditOthersLeaves { get; init; }

        public bool CanEditOwnLeaves { get; init; }

        public bool CanEditOthersSpecialHours { get; init; }

        public bool RequireApprovalForOwnLeave { get; init; }
    }
}
