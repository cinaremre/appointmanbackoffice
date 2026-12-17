using System.Text.Json;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Features.Commands.ManageFeatureCatalog
{
    /// <summary>Admin: yeni özellik tanımı oluşturur (core veya add-on).</summary>
    public class CreateFeatureDefinitionByAdminCommand : IRequest<Result<Guid>>
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public FeatureKind Kind { get; set; } = FeatureKind.AddOn;
        public FeatureUnit Unit { get; set; } = FeatureUnit.None;
        public bool IsConfigurable { get; set; } = true;
        public int? DefaultQuota { get; set; }
        public int SortOrder { get; set; }
        public string? Icon { get; set; }
        public string? GroupName { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class CreateFeatureDefinitionByAdminCommandHandler
        : IRequestHandler<CreateFeatureDefinitionByAdminCommand, Result<Guid>>
    {
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public CreateFeatureDefinitionByAdminCommandHandler(
            IRepository<FeatureDefinition> featureRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _featureRepository = featureRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<Guid>> Handle(
            CreateFeatureDefinitionByAdminCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var code = (request.Code ?? string.Empty).Trim();

                var existing = await _featureRepository.FindAsync(
                    d => d.Code == code && !d.IsDeleted, cancellationToken);

                if (existing.Count > 0)
                    return Result<Guid>.Failure(Error.Conflict("Bu kodla bir özellik zaten tanımlı."));

                var definition = new FeatureDefinition(
                    code,
                    request.Name,
                    request.Description,
                    request.Kind,
                    request.Unit,
                    request.IsConfigurable,
                    request.DefaultQuota,
                    request.SortOrder,
                    request.Icon,
                    request.GroupName);

                if (!request.IsActive)
                    definition.Deactivate();

                await _featureRepository.AddAsync(definition, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink, _auditContext, _currentUser.UserId, null,
                    "FeatureDefinition", definition.Id.ToString(), "Create",
                    null,
                    JsonSerializer.Serialize(new { definition.Code, definition.Name, definition.Kind }),
                    null, cancellationToken);

                return Result<Guid>.Success(definition.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Özellik tanımı oluşturulamadı.", ex.Message));
            }
        }
    }

    /// <summary>Admin: mevcut özellik tanımını günceller.</summary>
    public class UpdateFeatureDefinitionByAdminCommand : IRequest<Result<bool>>
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public FeatureKind Kind { get; set; } = FeatureKind.AddOn;
        public FeatureUnit Unit { get; set; } = FeatureUnit.None;
        public bool IsConfigurable { get; set; } = true;
        public int? DefaultQuota { get; set; }
        public int SortOrder { get; set; }
        public string? Icon { get; set; }
        public string? GroupName { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class UpdateFeatureDefinitionByAdminCommandHandler
        : IRequestHandler<UpdateFeatureDefinitionByAdminCommand, Result<bool>>
    {
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public UpdateFeatureDefinitionByAdminCommandHandler(
            IRepository<FeatureDefinition> featureRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _featureRepository = featureRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<bool>> Handle(
            UpdateFeatureDefinitionByAdminCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var definition = await _featureRepository.GetByIdAsync(request.Id, cancellationToken);

                if (definition is null || definition.IsDeleted)
                    return Result<bool>.Failure(Error.NotFound("Özellik", request.Id.ToString()));

                if (definition.Kind == FeatureKind.Core && (!request.IsActive || request.Kind != FeatureKind.Core))
                    return Result<bool>.Failure(FeatureErrors.CoreImmutable());

                var oldValues = JsonSerializer.Serialize(new
                {
                    definition.Name,
                    definition.Kind,
                    definition.Unit,
                    definition.IsConfigurable,
                    definition.DefaultQuota,
                    definition.IsActive
                });

                definition.SetName(request.Name);
                definition.SetDescription(request.Description);
                definition.SetClassification(
                    request.Kind,
                    request.Unit,
                    request.IsConfigurable,
                    request.DefaultQuota,
                    request.SortOrder,
                    request.Icon,
                    request.GroupName);

                if (request.IsActive)
                    definition.Activate();
                else
                    definition.Deactivate();

                await _featureRepository.UpdateAsync(definition, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink, _auditContext, _currentUser.UserId, null,
                    "FeatureDefinition", definition.Id.ToString(), "Update",
                    oldValues,
                    JsonSerializer.Serialize(new
                    {
                        definition.Name,
                        definition.Kind,
                        definition.Unit,
                        definition.IsConfigurable,
                        definition.DefaultQuota,
                        definition.IsActive
                    }),
                    null, cancellationToken);

                return Result<bool>.Success(true);
            }
            catch (DomainException ex)
            {
                return Result<bool>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<bool>.Failure(Error.Internal("Özellik tanımı güncellenemedi.", ex.Message));
            }
        }
    }
}
