using MediatR;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Admin.AppUpdates.Queries.GetAdminAppUpdatePolicies
{
    public class GetAdminAppUpdatePoliciesQueryHandler
        : IRequestHandler<GetAdminAppUpdatePoliciesQuery, Result<IReadOnlyList<AdminAppUpdatePolicyDto>>>
    {
        private readonly IRepository<AppUpdatePolicy> _policyRepository;

        public GetAdminAppUpdatePoliciesQueryHandler(IRepository<AppUpdatePolicy> policyRepository)
        {
            _policyRepository = policyRepository;
        }

        public async Task<Result<IReadOnlyList<AdminAppUpdatePolicyDto>>> Handle(
            GetAdminAppUpdatePoliciesQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var policies = await _policyRepository.FindAsync(p => !p.IsDeleted, cancellationToken);

                var result = policies
                    .OrderBy(p => p.Platform, StringComparer.Ordinal)
                    .Select(p => new AdminAppUpdatePolicyDto
                    {
                        Id = p.Id,
                        Platform = p.Platform,
                        MinVersion = p.MinVersion,
                        LatestVersion = p.LatestVersion,
                        StoreUrl = p.StoreUrl,
                        ForceMessage = p.ForceMessage,
                        OptionalMessage = p.OptionalMessage,
                        IsActive = p.IsActive,
                        UpdatedAt = p.UpdatedAt
                    })
                    .ToList();

                return Result<IReadOnlyList<AdminAppUpdatePolicyDto>>.Success(result);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<AdminAppUpdatePolicyDto>>.Failure(
                    Error.Internal("Uygulama güncelleme kuralları getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
