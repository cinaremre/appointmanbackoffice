using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Admin.AppUpdates.Commands.UpsertAppUpdatePolicy
{
    public class UpsertAppUpdatePolicyCommandHandler
        : IRequestHandler<UpsertAppUpdatePolicyCommand, Result<AdminAppUpdatePolicyDto>>
    {
        private readonly IRepository<AppUpdatePolicy> _policyRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public UpsertAppUpdatePolicyCommandHandler(
            IRepository<AppUpdatePolicy> policyRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _policyRepository = policyRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<AdminAppUpdatePolicyDto>> Handle(
            UpsertAppUpdatePolicyCommand request,
            CancellationToken cancellationToken)
        {
            if (!AppUpdateRules.TryNormalizePlatform(request.Platform, out var platform))
            {
                return Result<AdminAppUpdatePolicyDto>.Failure(
                    Error.Validation("Geçersiz platform. Değer 'ios' veya 'android' olmalıdır."));
            }

            try
            {
                var existing = (await _policyRepository.FindAsync(
                    p => p.Platform == platform && !p.IsDeleted,
                    cancellationToken)).FirstOrDefault();

                string? oldValues = null;
                AppUpdatePolicy policy;

                if (existing is null)
                {
                    policy = new AppUpdatePolicy(
                        platform,
                        request.MinVersion,
                        request.LatestVersion,
                        request.StoreUrl,
                        request.ForceMessage,
                        request.OptionalMessage,
                        request.IsActive);

                    await _policyRepository.AddAsync(policy, cancellationToken);
                }
                else
                {
                    oldValues = $"MinVersion={existing.MinVersion}; LatestVersion={existing.LatestVersion}; "
                        + $"StoreUrl={existing.StoreUrl}; IsActive={existing.IsActive}";

                    existing.Update(
                        request.MinVersion,
                        request.LatestVersion,
                        request.StoreUrl,
                        request.ForceMessage,
                        request.OptionalMessage,
                        request.IsActive);

                    await _policyRepository.UpdateAsync(existing, cancellationToken);
                    policy = existing;
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                var dto = new AdminAppUpdatePolicyDto
                {
                    Id = policy.Id,
                    Platform = policy.Platform,
                    MinVersion = policy.MinVersion,
                    LatestVersion = policy.LatestVersion,
                    StoreUrl = policy.StoreUrl,
                    ForceMessage = policy.ForceMessage,
                    OptionalMessage = policy.OptionalMessage,
                    IsActive = policy.IsActive,
                    UpdatedAt = policy.UpdatedAt
                };

                await AdminAuditRecorder.RecordAsync(
                    _auditSink,
                    _auditContext,
                    _currentUser.UserId,
                    businessId: null,
                    entityType: "AppUpdatePolicy",
                    entityId: policy.Id.ToString(),
                    action: "UpsertAppUpdatePolicy",
                    oldValues: oldValues,
                    newValues: $"Platform={policy.Platform}; MinVersion={policy.MinVersion}; "
                        + $"LatestVersion={policy.LatestVersion}; StoreUrl={policy.StoreUrl}; "
                        + $"IsActive={policy.IsActive}",
                    reason: request.Reason,
                    cancellationToken: cancellationToken);

                return Result<AdminAppUpdatePolicyDto>.Success(dto);
            }
            catch (DomainException ex)
            {
                return Result<AdminAppUpdatePolicyDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<AdminAppUpdatePolicyDto>.Failure(
                    Error.Internal("Uygulama güncelleme kuralı kaydedilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
