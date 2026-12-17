using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public sealed class CapacityScope(IUnitOfWork db, ICurrentUserService caller, IFeatureAccessService features)
{
    public Guid Actor => caller.UserId ?? Guid.Empty;
    public async Task<Result<Business>> Check(Guid id, string? code, CancellationToken ct, bool owner = false)
    {
        var member = await BusinessMembership.EnsureMemberAsync(db.Repository<Business>(), db.Repository<Employee>(), caller, id, ct, !owner);
        if (member.IsFailure) return member;
        if (owner && member.Value!.OwnerId != Actor)
            return Result<Business>.Failure(Error.Forbidden("Yalnızca işletme sahibi bu işlemi yapabilir."));
        if (code != null && !await features.IsEnabledAsync(id, code, ct))
            return Result<Business>.Failure(FeatureErrors.NotEnabled(code));
        return member;
    }

    public async Task<bool> ValidTargets(Guid business, Guid? service, Guid? employee, CancellationToken ct)
    {
        if (service.HasValue)
        {
            var item = await db.Repository<Service>().GetByIdAsync(service.Value, ct);
            if (item == null || item.IsDeleted || !item.IsActive || item.BusinessId != business) return false;
        }
        if (employee.HasValue)
        {
            var staff = await db.Repository<Employee>().GetByIdAsync(employee.Value, ct);
            if (staff == null || staff.IsDeleted || !staff.IsActive || staff.BusinessId != business) return false;
        }
        return true;
    }
}
