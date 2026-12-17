using System.Text.Json;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Features.Commands.SavePlanFeatureMatrix
{
    /// <summary>Admin: plan matrisini tek istekte kaydeder.</summary>
    public class SavePlanFeatureMatrixCommand : IRequest<Result<bool>>
    {
        public Guid PlanId { get; set; }
        public List<PlanFeatureMatrixItem> Features { get; set; } = new();
    }

    public class PlanFeatureMatrixItem
    {
        public string FeatureCode { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public int? IncludedQuota { get; set; }
    }

    public class SavePlanFeatureMatrixCommandHandler
        : IRequestHandler<SavePlanFeatureMatrixCommand, Result<bool>>
    {
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<PlanFeature> _planFeatureRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public SavePlanFeatureMatrixCommandHandler(
            IRepository<SubscriptionPlan> planRepository,
            IRepository<PlanFeature> planFeatureRepository,
            IRepository<FeatureDefinition> featureRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _planRepository = planRepository;
            _planFeatureRepository = planFeatureRepository;
            _featureRepository = featureRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<bool>> Handle(
            SavePlanFeatureMatrixCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var plan = await _planRepository.GetByIdAsync(request.PlanId, cancellationToken);

                if (plan is null || plan.IsDeleted)
                    return Result<bool>.Failure(Error.NotFound("Paket", request.PlanId.ToString()));

                var definitions = await _featureRepository.FindAsync(
                    d => !d.IsDeleted, cancellationToken);
                var definitionByCode = definitions.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);

                var existing = await _planFeatureRepository.FindAsync(
                    p => p.PlanId == request.PlanId && !p.IsDeleted, cancellationToken);
                var existingByFeature = existing.ToDictionary(p => p.FeatureId);

                var before = JsonSerializer.Serialize(existing.Select(p => new { p.FeatureId, p.IsEnabled, p.IncludedQuota }));
                if (request.Features is null || request.Features.Any(i => i is null || string.IsNullOrWhiteSpace(i.FeatureCode))
                    || request.Features.Select(i => i.FeatureCode).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Features.Count)
                    return Result<bool>.Failure(Error.Validation("Her özellik kodu yalnızca bir kez gönderilmelidir."));

                var desired = new Dictionary<Guid, PlanFeatureMatrixItem>();

                foreach (var item in request.Features)
                {
                    if (!definitionByCode.TryGetValue(item.FeatureCode, out var definition))
                        return Result<bool>.Failure(
                            Error.Validation($"Bilinmeyen özellik kodu: {item.FeatureCode}"));

                    if (item.IncludedQuota.HasValue && item.IncludedQuota.Value < 0)
                        return Result<bool>.Failure(Error.Validation("Kota negatif olamaz."));

                    if (definition.Kind == Domain.Enums.FeatureKind.Core && !item.IsEnabled)
                        return Result<bool>.Failure(Error.Validation("Temel özellikler kapatılamaz."));
                    desired[definition.Id] = item;

                    if (existingByFeature.TryGetValue(definition.Id, out var planFeature))
                    {
                        planFeature.SetEnabled(item.IsEnabled);
                        planFeature.SetQuota(item.IncludedQuota);
                        await _planFeatureRepository.UpdateAsync(planFeature, cancellationToken);
                    }
                    else
                    {
                        var created = new PlanFeature(
                            request.PlanId, definition.Id, item.IsEnabled, item.IncludedQuota);
                        await _planFeatureRepository.AddAsync(created, cancellationToken);
                    }
                }

                // İstekte yer almayan mevcut satırlar devre dışı bırakılır.
                foreach (var stale in existing.Where(p => !desired.ContainsKey(p.FeatureId) && definitions.Any(d => d.Id == p.FeatureId && d.Kind != Domain.Enums.FeatureKind.Core)))
                {
                    stale.SetEnabled(false);
                    await _planFeatureRepository.UpdateAsync(stale, cancellationToken);
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink, _auditContext, _currentUser.UserId, null,
                    "PlanFeatureMatrix", request.PlanId.ToString(), "Update",
                    before,
                    JsonSerializer.Serialize(request.Features),
                    null, cancellationToken);

                return Result<bool>.Success(true);
            }
            catch (DomainException ex)
            {
                return Result<bool>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<bool>.Failure(Error.Internal("Plan matrisi kaydedilemedi.", ex.Message));
            }
        }
    }
}
