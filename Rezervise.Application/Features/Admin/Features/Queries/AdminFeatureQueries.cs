using System.Text.Json;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Features.Queries.AdminFeatureEntitlements
{
    /// <summary>Admin: işletmenin efektif özellikleri, kaynağı, kotası ve kullanımı.</summary>
    public class GetBusinessEntitlementsQuery : IRequest<Result<BusinessEntitlementsDto>>
    {
        public Guid BusinessId { get; set; }
    }

    public class BusinessEntitlementsDto
    {
        public Guid BusinessId { get; init; }
        public IReadOnlyList<BusinessEntitlementItemDto> Features { get; init; }
            = Array.Empty<BusinessEntitlementItemDto>();
    }

    public class BusinessEntitlementItemDto
    {
        public Guid FeatureId { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public FeatureKind Kind { get; init; }
        public FeatureUnit Unit { get; init; }
        public bool IsEnabled { get; init; }
        public FeatureSource Source { get; init; }
        public bool IsConfigurable { get; init; }
        public bool CanDisable { get; init; }
        public int? Quota { get; init; }
        public int Used { get; init; }
        public int? Remaining { get; init; }
    }

    public class GetBusinessEntitlementsQueryHandler
        : IRequestHandler<GetBusinessEntitlementsQuery, Result<BusinessEntitlementsDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IFeatureAccessService _featureAccess;

        public GetBusinessEntitlementsQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<FeatureDefinition> featureRepository,
            IFeatureAccessService featureAccess)
        {
            _businessRepository = businessRepository;
            _featureRepository = featureRepository;
            _featureAccess = featureAccess;
        }

        public async Task<Result<BusinessEntitlementsDto>> Handle(
            GetBusinessEntitlementsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var business = await _businessRepository.GetByIdAsync(request.BusinessId, cancellationToken);

                if (business is null || business.IsDeleted)
                    return Result<BusinessEntitlementsDto>.Failure(
                        Error.NotFound("İşletme", request.BusinessId.ToString()));

                var definitions = await _featureRepository.FindAsync(
                    d => !d.IsDeleted, cancellationToken);

                var items = new List<BusinessEntitlementItemDto>();

                foreach (var definition in definitions
                    .OrderBy(d => d.SortOrder)
                    .ThenBy(d => d.Code, StringComparer.Ordinal))
                {
                    var access = await _featureAccess.GetAsync(
                        request.BusinessId, definition.Code, cancellationToken);

                    items.Add(new BusinessEntitlementItemDto
                    {
                        FeatureId = definition.Id,
                        Code = definition.Code,
                        Name = definition.Name,
                        Kind = definition.Kind,
                        Unit = definition.Unit,
                        IsEnabled = access.IsEnabled,
                        Source = access.Source,
                        IsConfigurable = access.IsConfigurable,
                        CanDisable = access.CanDisable,
                        Quota = access.Quota,
                        Used = access.Used,
                        Remaining = access.Remaining
                    });
                }

                return Result<BusinessEntitlementsDto>.Success(new BusinessEntitlementsDto
                {
                    BusinessId = request.BusinessId,
                    Features = items
                });
            }
            catch (Exception ex)
            {
                return Result<BusinessEntitlementsDto>.Failure(
                    Error.Internal("İşletme yetkileri getirilemedi.", ex.Message));
            }
        }
    }
}

namespace Rezervise.Application.Features.Admin.Features.Queries.AdminBusinessAddOns
{
    using Rezervise.Application.Common.DTOs;
    using Rezervise.Application.Features.Subscriptions.Common;

    /// <summary>Admin: işletmenin eklenti kayıtları.</summary>
    public class GetAdminBusinessAddOnsQuery : IRequest<Result<IReadOnlyList<AddOnDto>>>
    {
        public Guid BusinessId { get; set; }
    }

    public class GetAdminBusinessAddOnsQueryHandler
        : IRequestHandler<GetAdminBusinessAddOnsQuery, Result<IReadOnlyList<AddOnDto>>>
    {
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;

        public GetAdminBusinessAddOnsQueryHandler(
            IRepository<BusinessFeatureAddOn> addOnRepository,
            IRepository<FeatureDefinition> featureRepository)
        {
            _addOnRepository = addOnRepository;
            _featureRepository = featureRepository;
        }

        public async Task<Result<IReadOnlyList<AddOnDto>>> Handle(
            GetAdminBusinessAddOnsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var addOns = await _addOnRepository.FindAsync(
                    a => a.BusinessId == request.BusinessId && !a.IsDeleted,
                    cancellationToken);

                var features = await _featureRepository.FindAsync(
                    f => !f.IsDeleted, cancellationToken);
                var featureById = features.ToDictionary(f => f.Id);

                var items = addOns
                    .OrderByDescending(a => a.CreatedAt)
                    .Select(a => SubscriptionMapping.ToAddOn(
                        a, featureById.TryGetValue(a.FeatureId, out var f) ? f : null))
                    .ToList();

                return Result<IReadOnlyList<AddOnDto>>.Success(items);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<AddOnDto>>.Failure(
                    Error.Internal("İşletme eklentileri getirilemedi.", ex.Message));
            }
        }
    }
}

namespace Rezervise.Application.Features.Admin.Features.Commands.GrantFeatureAddOnByAdmin
{
    /// <summary>Admin: işletmeye ödeme oluşturmadan eklenti tanımlar.</summary>
    public class GrantFeatureAddOnByAdminCommand : IRequest<Result<Guid>>
    {
        public Guid BusinessId { get; set; }
        public string FeatureCode { get; set; } = string.Empty;
        public EnumBillingPeriod BillingPeriod { get; set; } = EnumBillingPeriod.Monthly;
        public int Quantity { get; set; } = 1;
        public string? Reason { get; set; }
    }

    public class GrantFeatureAddOnByAdminCommandHandler
        : IRequestHandler<GrantFeatureAddOnByAdminCommand, Result<Guid>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<FeaturePrice> _priceRepository;
        private readonly IRepository<PlanFeature> _planFeatureRepository;
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeService _dateTime;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public GrantFeatureAddOnByAdminCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<FeatureDefinition> featureRepository,
            IRepository<FeaturePrice> priceRepository,
            IRepository<PlanFeature> planFeatureRepository,
            IRepository<BusinessFeatureAddOn> addOnRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IDateTimeService dateTime,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _businessRepository = businessRepository;
            _subscriptionRepository = subscriptionRepository;
            _featureRepository = featureRepository;
            _priceRepository = priceRepository;
            _planFeatureRepository = planFeatureRepository;
            _addOnRepository = addOnRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _dateTime = dateTime;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<Guid>> Handle(
            GrantFeatureAddOnByAdminCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var business = await _businessRepository.GetByIdAsync(request.BusinessId, cancellationToken);

                if (business is null || business.IsDeleted)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", request.BusinessId.ToString()));

                if (request.Quantity < 1)
                    return Result<Guid>.Failure(Error.Validation("Eklenti adedi en az 1 olmalıdır."));

                var features = await _featureRepository.FindAsync(
                    f => f.Code == request.FeatureCode && !f.IsDeleted, cancellationToken);
                var feature = features.FirstOrDefault();

                if (feature is null || !feature.IsActive || feature.Kind != FeatureKind.AddOn)
                    return Result<Guid>.Failure(FeatureErrors.AddOnNotAvailable());

                var now = _dateTime.UtcNow;

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => s.BusinessId == request.BusinessId && !s.IsDeleted, cancellationToken);
                var subscription = subscriptions
                    .Where(s => s.IsActiveAt(now))
                    .OrderByDescending(s => s.StartAt)
                    .FirstOrDefault();

                if (subscription is null)
                    return Result<Guid>.Failure(
                        Error.BusinessRule("İşletmenin aktif aboneliği bulunmuyor."));

                if (request.BillingPeriod != subscription.BillingPeriod || request.Quantity > 1 && feature.Unit != FeatureUnit.Message)
                    return Result<Guid>.Failure(Error.Validation("Abonelik dönemi veya eklenti adedi uygun değil."));
                var existing = await _addOnRepository.FindAsync(
                    a => a.BusinessId == request.BusinessId
                        && a.FeatureId == feature.Id
                        && !a.IsDeleted
                        && (a.Status == BusinessFeatureAddOnStatus.Active
                            || a.Status == BusinessFeatureAddOnStatus.Scheduled
                            || a.Status == BusinessFeatureAddOnStatus.CoveredByPlan),
                    cancellationToken);

                if (existing.Count > 0)
                    return Result<Guid>.Failure(FeatureErrors.AddOnAlreadyActive());

                var prices = await _priceRepository.FindAsync(
                    p => p.FeatureId == feature.Id
                        && p.BillingPeriod == request.BillingPeriod
                        && !p.IsDeleted,
                    cancellationToken);
                var price = prices
                    .Where(p => p.IsValidAt(now))
                    .OrderByDescending(p => p.ValidFrom)
                    .FirstOrDefault();

                if (price is null)
                    return Result<Guid>.Failure(FeatureErrors.AddOnNotAvailable(
                        "Bu eklenti için geçerli fiyat tanımlı değil."));

                var planFeatures = await _planFeatureRepository.FindAsync(
                    p => p.PlanId == subscription.PlanId
                        && p.FeatureId == feature.Id
                        && !p.IsDeleted
                        && p.IsEnabled,
                    cancellationToken);

                var endsAt = subscription.CurrentPeriodEnd ?? subscription.EndAt;
                var addOn = new BusinessFeatureAddOn(
                    request.BusinessId,
                    feature.Id,
                    price.Id,
                    request.BillingPeriod,
                    request.Quantity,
                    price.NetAmount,
                    price.VatRate,
                    price.GrossAmount,
                    price.Currency,
                    now,
                    endsAt,
                    _currentUser.UserId ?? Guid.Empty,
                    BusinessFeatureAddOnStatus.Active);

                if (planFeatures.Count > 0)
                    addOn.MarkCoveredByPlan(now);

                await _addOnRepository.AddAsync(addOn, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink, _auditContext, _currentUser.UserId, request.BusinessId,
                    "BusinessFeatureAddOn", addOn.Id.ToString(), "Grant",
                    null,
                    JsonSerializer.Serialize(new
                    {
                        feature.Code,
                        request.BillingPeriod,
                        request.Quantity,
                        addOn.Status
                    }),
                    request.Reason, cancellationToken);

                return Result<Guid>.Success(addOn.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Eklenti tanımlanamadı.", ex.Message));
            }
        }
    }
}

namespace Rezervise.Application.Features.Admin.Reports.Queries.GetFeatureRevenue
{
    /// <summary>Admin: özellik bazında eklenti MRR ve kullanım raporu.</summary>
    public class GetFeatureRevenueQuery : IRequest<Result<FeatureRevenueReportDto>>
    {
    }

    public class FeatureRevenueReportDto
    {
        public decimal TotalMrr { get; init; }
        public string Currency { get; init; } = "TRY";
        public IReadOnlyList<FeatureRevenueItemDto> Features { get; init; }
            = Array.Empty<FeatureRevenueItemDto>();
    }

    public class FeatureRevenueItemDto
    {
        public Guid FeatureId { get; init; }
        public string FeatureCode { get; init; } = string.Empty;
        public string FeatureName { get; init; } = string.Empty;
        public int ActiveBusinessCount { get; init; }
        public int ActiveAddOnCount { get; init; }
        public int Trials { get; init; }
        public int Paying { get; init; }
        public int Overrides { get; init; }
        public int Using { get; init; }
        public int CancelScheduled { get; init; }
        public decimal ProviderCost { get; init; }
        public DateTime? LastUsed { get; init; }
        public decimal Mrr { get; init; }
        public int PeriodUsage { get; init; }
        public string Currency { get; init; } = "TRY";
    }

    public class GetFeatureRevenueQueryHandler
        : IRequestHandler<GetFeatureRevenueQuery, Result<FeatureRevenueReportDto>>
    {
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<FeatureUsage> _usageRepository;
        private readonly IDateTimeService _dateTime;

        private readonly IUnitOfWork? _db;
        public GetFeatureRevenueQueryHandler(
            IRepository<BusinessFeatureAddOn> addOnRepository,
            IRepository<FeatureDefinition> featureRepository,
            IRepository<FeatureUsage> usageRepository,
            IDateTimeService dateTime, IUnitOfWork? db = null)
        {
            _db = db;
            _addOnRepository = addOnRepository;
            _featureRepository = featureRepository;
            _usageRepository = usageRepository;
            _dateTime = dateTime;
        }

        public async Task<Result<FeatureRevenueReportDto>> Handle(
            GetFeatureRevenueQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var now = _dateTime.UtcNow;
                var period = $"{now.Year}-{now.Month:00}";

                var addOns = await _addOnRepository.FindAsync(
                    a => !a.IsDeleted
                        && a.Status == BusinessFeatureAddOnStatus.Active
                        && a.StartsAt <= now,
                    cancellationToken);

                var activeAddOns = addOns
                    .Where(a => a.EndsAt is null || now < a.EndsAt.Value)
                    .ToList();

                var features = await _featureRepository.FindAsync(
                    f => !f.IsDeleted, cancellationToken);
                var usages = await _usageRepository.FindAsync(
                    u => u.UsagePeriod == period && !u.IsDeleted, cancellationToken);
                var usageByFeature = usages
                    .GroupBy(u => u.FeatureId)
                    .ToDictionary(g => g.Key, g => g.Sum(u => u.UsedQuantity));

                var trials = _db == null ? new List<FeatureTrial>() : (await _db.Repository<FeatureTrial>().FindAsync(
                    x => x.EndsAt > now && x.StartsAt <= now && !x.IsDeleted,cancellationToken)).ToList();
                var overrides = _db == null ? new List<BusinessFeatureOverride>() : (await _db.Repository<BusinessFeatureOverride>().FindAsync(
                    x => x.IsEnabled && x.ValidFrom <= now && (x.ValidUntil == null || x.ValidUntil > now) && !x.IsDeleted,cancellationToken)).ToList();
                var sent = _db == null ? new List<MessageLog>() : (await _db.Repository<MessageLog>().FindAsync(
                    x => x.UsagePeriod == period && x.SentAt != null && !x.Released && !x.IsDeleted,cancellationToken)).ToList();
                var ids = activeAddOns.Select(x=>x.Id).ToArray();
                var charged = new HashSet<Guid>();
                if (_db != null && ids.Length != 0)
                {
                    var charges = await _db.Repository<SubscriptionPaymentLine>().FindAsync(x => !x.IsDeleted &&
                        x.BusinessFeatureAddOnId != null && ids.Contains(x.BusinessFeatureAddOnId.Value) &&
                        x.LineType == SubscriptionPaymentLineType.AddOn,cancellationToken);
                    var paymentIds = charges.Select(x=>x.PaymentId).Distinct().ToArray();
                    var settled = (await _db.Repository<SubscriptionPayment>().FindAsync(x => paymentIds.Contains(x.Id) &&
                        !x.IsDeleted && !x.IsRefund && x.Status == EnumSubscriptionPaymentStatus.Paid && x.PeriodEnd > now,
                        cancellationToken)).Select(x=>x.Id).ToHashSet();
                    charged = charges.Where(x=>settled.Contains(x.PaymentId)).Select(x=>x.BusinessFeatureAddOnId!.Value).ToHashSet();
                }
                var items = features.Where(x=>x.Kind==FeatureKind.AddOn).Select(feature =>
                    {
                        var key = feature.Id;
                        var g = activeAddOns.Where(a=>a.FeatureId==key).ToArray();
                        var currency = g.FirstOrDefault()?.Currency ?? "TRY";
                        var current = usages.Where(x=>x.FeatureId==key && x.UsedQuantity>0).ToArray();
                        var channel = feature.Code switch { "SMS_REMINDER"=>"Sms","WHATSAPP_REMINDER"=>"WhatsApp",_=>null };

                        var mrr = g.Where(a=>_db==null || charged.Contains(a.Id)).Sum(a =>
                        {
                            var totalNet = a.UnitNetAmount * a.Quantity;
                            return a.BillingPeriod == EnumBillingPeriod.Yearly
                                ? totalNet / 12m
                                : totalNet;
                        });

                        return new FeatureRevenueItemDto
                        {
                            FeatureId = key,
                            Trials = trials.Count(x=>x.FeatureId==key),
                            Overrides = overrides.Where(x=>x.FeatureId==key).Select(x=>x.BusinessId).Distinct().Count(),
                            Paying = g.Count(x=>charged.Contains(x.Id)),
                            Using = current.Length,
                            LastUsed = current.Select(x=>(DateTime?)(x.UpdatedAt??x.CreatedAt)).Max(),
                            CancelScheduled = g.Count(x=>x.CancelAtPeriodEnd),
                            ProviderCost = channel == null ? 0 : sent.Where(x=>x.Channel==channel).Sum(x=>x.Cost),
                            FeatureCode = feature?.Code ?? string.Empty,
                            FeatureName = feature?.Name ?? "Bilinmeyen",
                            ActiveBusinessCount = g.Select(a => a.BusinessId).Distinct().Count(),
                            ActiveAddOnCount = g.Count(),
                            Mrr = Math.Round(mrr, 2, MidpointRounding.AwayFromZero),
                            PeriodUsage = usageByFeature.TryGetValue(key, out var used) ? used : 0,
                            Currency = currency
                        };
                    })
                    .OrderByDescending(i => i.Mrr)
                    .ThenBy(i => i.FeatureCode)
                    .ToList();

                return Result<FeatureRevenueReportDto>.Success(new FeatureRevenueReportDto
                {
                    TotalMrr = Math.Round(items.Sum(i => i.Mrr), 2, MidpointRounding.AwayFromZero),
                    Currency = items.FirstOrDefault()?.Currency ?? "TRY",
                    Features = items
                });
            }
            catch (Exception ex)
            {
                return Result<FeatureRevenueReportDto>.Failure(
                    Error.Internal("Eklenti gelir raporu hesaplanamadı.", ex.Message));
            }
        }
    }
}
