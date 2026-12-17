using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Features.Queries.GetMyFeatures
{
    /// <summary>İşletmenin efektif özellikleri; sahip ve çalışan okuyabilir.</summary>
    public class GetMyFeaturesQuery : IRequest<Result<IReadOnlyList<FeatureEntitlementDto>>>
    {
        public Guid BusinessId { get; set; }
    }

    public class GetMyFeaturesQueryHandler
        : IRequestHandler<GetMyFeaturesQuery, Result<IReadOnlyList<FeatureEntitlementDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly IFeatureAccessService _featureAccess;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeService _dateTime;

        public GetMyFeaturesQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<Employee> employeeRepository,
            IRepository<FeatureDefinition> featureRepository,
            IRepository<BusinessFeatureAddOn> addOnRepository,
            IFeatureAccessService featureAccess,
            ICurrentUserService currentUser,
            IDateTimeService dateTime)
        {
            _businessRepository = businessRepository;
            _employeeRepository = employeeRepository;
            _featureRepository = featureRepository;
            _addOnRepository = addOnRepository;
            _featureAccess = featureAccess;
            _currentUser = currentUser;
            _dateTime = dateTime;
        }

        public async Task<Result<IReadOnlyList<FeatureEntitlementDto>>> Handle(
            GetMyFeaturesQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var member = await BusinessMembership.EnsureMemberAsync(
                    _businessRepository, _employeeRepository, _currentUser,
                    request.BusinessId, cancellationToken);

                if (member.IsFailure)
                    return Result<IReadOnlyList<FeatureEntitlementDto>>.Failure(member.Error!);

                var definitions = await _featureRepository.FindAsync(
                    d => !d.IsDeleted && d.IsActive, cancellationToken);

                var addOns = await _addOnRepository.FindAsync(
                    a => a.BusinessId == request.BusinessId && !a.IsDeleted, cancellationToken);

                var activeAddOnByFeature = addOns
                    .Where(a => a.Status == BusinessFeatureAddOnStatus.Active
                        || a.Status == BusinessFeatureAddOnStatus.Scheduled
                        || a.Status == BusinessFeatureAddOnStatus.CoveredByPlan)
                    .GroupBy(a => a.FeatureId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.CreatedAt).First());

                var now = _dateTime.UtcNow;
                var periodEnd = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc)
                    .AddMonths(1);

                var items = new List<FeatureEntitlementDto>();

                foreach (var definition in definitions
                    .OrderBy(d => d.SortOrder)
                    .ThenBy(d => d.Code, StringComparer.Ordinal))
                {
                    var access = await _featureAccess.GetAsync(
                        request.BusinessId, definition.Code, cancellationToken);

                    activeAddOnByFeature.TryGetValue(definition.Id, out var addOn);

                    items.Add(new FeatureEntitlementDto
                    {
                        Code = definition.Code,
                        Name = definition.Name,
                        Description = definition.Description,
                        Kind = definition.Kind,
                        Unit = definition.Unit,
                        Source = access.Source,
                        IsEnabled = access.IsEnabled,
                        IsConfigurable = access.IsConfigurable,
                        CanDisable = access.CanDisable,
                        GroupName = definition.GroupName,
                        SortOrder = definition.SortOrder,
                        Quota = access.Quota.HasValue || access.Used > 0
                            ? new FeatureQuotaDto
                            {
                                Included = access.Quota,
                                Used = access.Used,
                                Remaining = access.Remaining,
                                PeriodEnd = periodEnd
                            }
                            : null,
                        AddOn = addOn is null
                            ? null
                            : new FeatureAddOnInfoDto
                            {
                                Active = true,
                                Quantity = addOn.Quantity,
                                UnitNetAmount = addOn.UnitNetAmount,
                                Currency = addOn.Currency,
                                CancelAtPeriodEnd = addOn.CancelAtPeriodEnd,
                                EndsAt = addOn.EndsAt
                            }
                    });
                }

                return Result<IReadOnlyList<FeatureEntitlementDto>>.Success(items);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<FeatureEntitlementDto>>.Failure(
                    Error.Internal("Özellikler getirilemedi.", ex.Message));
            }
        }
    }
}

namespace Rezervise.Application.Features.Features.Commands.SetFeaturePreference
{
    /// <summary>
    /// İşletme sahibinin opsiyonel özelliği aç/kapat tercihi. Faturalama
    /// değişmez; Core kapatılamaz.
    /// </summary>
    public class SetFeaturePreferenceCommand : IRequest<Result<FeatureEntitlementDto>>
    {
        public Guid BusinessId { get; set; }
        public string Code { get; set; } = string.Empty;
        public bool Enabled { get; set; }
    }

    public class SetFeaturePreferenceCommandHandler
        : IRequestHandler<SetFeaturePreferenceCommand, Result<FeatureEntitlementDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<BusinessFeaturePreference> _preferenceRepository;
        private readonly IFeatureAccessService _featureAccess;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;

        public SetFeaturePreferenceCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<Employee> employeeRepository,
            IRepository<FeatureDefinition> featureRepository,
            IRepository<BusinessFeaturePreference> preferenceRepository,
            IFeatureAccessService featureAccess,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork)
        {
            _businessRepository = businessRepository;
            _employeeRepository = employeeRepository;
            _featureRepository = featureRepository;
            _preferenceRepository = preferenceRepository;
            _featureAccess = featureAccess;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<FeatureEntitlementDto>> Handle(
            SetFeaturePreferenceCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owner = await BusinessMembership.EnsureOwnerAsync(
                    _businessRepository, _employeeRepository, _currentUser,
                    request.BusinessId, cancellationToken);

                if (owner.IsFailure)
                    return Result<FeatureEntitlementDto>.Failure(owner.Error!);

                var definitions = await _featureRepository.FindAsync(
                    d => d.Code == request.Code && !d.IsDeleted, cancellationToken);
                var definition = definitions.FirstOrDefault();

                if (definition is null || !definition.IsActive)
                    return Result<FeatureEntitlementDto>.Failure(
                        Error.NotFound("Özellik", request.Code));

                var isCore = definition.Kind == FeatureKind.Core
                    || FeatureCodes.BasicDefaults.Contains(definition.Code);

                if (isCore)
                    return Result<FeatureEntitlementDto>.Failure(FeatureErrors.CoreImmutable());

                if (!definition.IsConfigurable)
                    return Result<FeatureEntitlementDto>.Failure(FeatureErrors.NotEnabled());

                var access = await _featureAccess.GetAsync(
                    request.BusinessId, definition.Code, cancellationToken);

                var hasEntitlement = access.IsEnabled
                    || access.Source == FeatureSource.Preference;

                if (!hasEntitlement)
                    return Result<FeatureEntitlementDto>.Failure(FeatureErrors.NotEnabled());

                var userId = _currentUser.UserId ?? Guid.Empty;
                var preferences = await _preferenceRepository.FindAsync(
                    p => p.BusinessId == request.BusinessId
                        && p.FeatureId == definition.Id
                        && !p.IsDeleted,
                    cancellationToken);

                var preference = preferences.FirstOrDefault();

                if (preference is null)
                {
                    preference = new BusinessFeaturePreference(
                        request.BusinessId, definition.Id, request.Enabled, userId, definition.Kind);
                    await _preferenceRepository.AddAsync(preference, cancellationToken);
                }
                else
                {
                    preference.Set(request.Enabled, definition.Kind, userId);
                    await _preferenceRepository.UpdateAsync(preference, cancellationToken);
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                var updated = await _featureAccess.GetAsync(
                    request.BusinessId, definition.Code, cancellationToken);

                return Result<FeatureEntitlementDto>.Success(new FeatureEntitlementDto
                {
                    Code = definition.Code,
                    Name = definition.Name,
                    Description = definition.Description,
                    Kind = definition.Kind,
                    Unit = definition.Unit,
                    Source = updated.Source,
                    IsEnabled = updated.IsEnabled,
                    IsConfigurable = updated.IsConfigurable,
                    CanDisable = updated.CanDisable,
                    GroupName = definition.GroupName,
                    SortOrder = definition.SortOrder
                });
            }
            catch (DomainException ex)
            {
                return Result<FeatureEntitlementDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<FeatureEntitlementDto>.Failure(
                    Error.Internal("Özellik tercihi kaydedilemedi.", ex.Message));
            }
        }
    }
}

namespace Rezervise.Application.Features.Features.Queries.GetMyFeatureUsage
{
    /// <summary>Dönemsel kota kullanımı (SMS/WhatsApp mesaj, rezervasyon vb.).</summary>
    public class GetMyFeatureUsageQuery : IRequest<Result<IReadOnlyList<FeatureUsageDto>>>
    {
        public Guid BusinessId { get; set; }
        public string? Period { get; set; }
    }

    public class GetMyFeatureUsageQueryHandler
        : IRequestHandler<GetMyFeatureUsageQuery, Result<IReadOnlyList<FeatureUsageDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<FeatureUsage> _usageRepository;
        private readonly IFeatureAccessService _featureAccess;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeService _dateTime;

        public GetMyFeatureUsageQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<Employee> employeeRepository,
            IRepository<FeatureDefinition> featureRepository,
            IRepository<FeatureUsage> usageRepository,
            IFeatureAccessService featureAccess,
            ICurrentUserService currentUser,
            IDateTimeService dateTime)
        {
            _businessRepository = businessRepository;
            _employeeRepository = employeeRepository;
            _featureRepository = featureRepository;
            _usageRepository = usageRepository;
            _featureAccess = featureAccess;
            _currentUser = currentUser;
            _dateTime = dateTime;
        }

        public async Task<Result<IReadOnlyList<FeatureUsageDto>>> Handle(
            GetMyFeatureUsageQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var member = await BusinessMembership.EnsureMemberAsync(
                    _businessRepository, _employeeRepository, _currentUser,
                    request.BusinessId, cancellationToken);

                if (member.IsFailure)
                    return Result<IReadOnlyList<FeatureUsageDto>>.Failure(member.Error!);

                var now = _dateTime.UtcNow;
                var currentPeriod = $"{now.Year}-{now.Month:00}";
                var period = string.IsNullOrWhiteSpace(request.Period)
                    ? currentPeriod
                    : request.Period!.Trim();

                if (period.Length != 7 || period[4] != '-')
                    return Result<IReadOnlyList<FeatureUsageDto>>.Failure(
                        Error.Validation("Dönem YYYY-MM biçiminde olmalıdır."));

                var definitions = await _featureRepository.FindAsync(
                    d => !d.IsDeleted, cancellationToken);
                var definitionById = definitions.ToDictionary(d => d.Id);

                var usages = await _usageRepository.FindAsync(
                    u => u.BusinessId == request.BusinessId
                        && u.UsagePeriod == period
                        && !u.IsDeleted,
                    cancellationToken);

                var usageByFeature = usages
                    .GroupBy(u => u.FeatureId)
                    .ToDictionary(g => g.Key, g => g.Sum(u => u.UsedQuantity));

                var items = new List<FeatureUsageDto>();

                foreach (var definition in definitions
                    .Where(d => d.Unit != FeatureUnit.None || usageByFeature.ContainsKey(d.Id))
                    .OrderBy(d => d.SortOrder))
                {
                    var used = usageByFeature.TryGetValue(definition.Id, out var value) ? value : 0;
                    int? quota = null;

                    if (period == currentPeriod)
                    {
                        var access = await _featureAccess.GetAsync(
                            request.BusinessId, definition.Code, cancellationToken);
                        quota = access.Quota;
                    }
                    else if (definition.DefaultQuota.HasValue)
                    {
                        quota = definition.DefaultQuota;
                    }

                    items.Add(new FeatureUsageDto
                    {
                        Code = definition.Code,
                        Name = definition.Name,
                        Unit = definition.Unit,
                        Period = period,
                        Used = used,
                        Quota = quota,
                        Remaining = quota.HasValue ? Math.Max(0, quota.Value - used) : null
                    });
                }

                return Result<IReadOnlyList<FeatureUsageDto>>.Success(items);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<FeatureUsageDto>>.Failure(
                    Error.Internal("Kullanım bilgileri getirilemedi.", ex.Message));
            }
        }
    }
}
