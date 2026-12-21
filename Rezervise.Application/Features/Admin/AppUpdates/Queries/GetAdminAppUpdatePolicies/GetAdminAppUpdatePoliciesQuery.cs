using MediatR;
using Rezervise.Application.Common.Results;

namespace Rezervise.Application.Features.Admin.AppUpdates.Queries.GetAdminAppUpdatePolicies
{
    /// <summary>Backoffice: tüm platform sürüm kurallarını listeler.</summary>
    public class GetAdminAppUpdatePoliciesQuery
        : IRequest<Result<IReadOnlyList<AdminAppUpdatePolicyDto>>>
    {
    }
}
