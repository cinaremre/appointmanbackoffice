using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Infrastructure.Services
{
    /// <summary>
    /// Özellik erişim kararının tek kaynağı (doküman Modül 14.4 + prompt §0.4).
    ///
    /// Öncelik sırası:
    /// 1. Aktif BusinessFeatureOverride - IsEnabled ve QuotaOverride en yüksek.
    ///    Geçerlilik aralığı [ValidFrom, ValidUntil); süresi dolmuş override yok sayılır.
    /// 2. Aktif BusinessFeatureAddOn - satın alınmış eklenti.
    /// 3. Aktif abonelik planındaki PlanFeature - IsEnabled ve IncludedQuota.
    /// 4. Core varsayılanı - FeatureDefinition.Kind == Core (legacy BasicDefaults uyumlu).
    /// 5. Aksi halde erişim yok.
    ///
    /// BusinessFeaturePreference yalnızca hakkı olan opsiyonel özelliği kapatır;
    /// Core ve hakkı olunmayan özelliklerde etkisizdir.
    ///
    /// Kota: null = sınırsız. TryReserveQuota dönemlik FeatureUsage kaydını
    /// upsert eder; aşım varsa sayaç değiştirmeden false döner.
    /// </summary>
    public class FeatureAccessService : IFeatureAccessService
    {
        private readonly IRepository<BusinessFeatureOverride> _overrideRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<PlanFeature> _planFeatureRepository;
        private readonly IRepository<FeatureDefinition> _featureDefinitionRepository;
        private readonly IRepository<FeatureUsage> _usageRepository;
        private readonly IRepository<FeatureTrial>? _trials;
        private readonly IDateTimeService _dateTime;
        private readonly IRepository<BusinessFeatureAddOn>? _addOnRepository;
        private readonly IRepository<BusinessFeaturePreference>? _preferenceRepository;

        private readonly Rezervise.Application.Common.Diagnostics.RezerviseMetrics? _metrics;
        public FeatureAccessService(
            IRepository<BusinessFeatureOverride> overrideRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<PlanFeature> planFeatureRepository,
            IRepository<FeatureDefinition> featureDefinitionRepository,
            IRepository<FeatureUsage> usageRepository,
            IDateTimeService dateTime,
            IRepository<BusinessFeatureAddOn>? addOnRepository = null,
            IRepository<BusinessFeaturePreference>? preferenceRepository = null,
            Rezervise.Application.Common.Diagnostics.RezerviseMetrics? metrics = null, IRepository<FeatureTrial>? trials = null)
        {
            _overrideRepository = overrideRepository;
            _subscriptionRepository = subscriptionRepository;
            _planFeatureRepository = planFeatureRepository;
            _featureDefinitionRepository = featureDefinitionRepository;
            _usageRepository = usageRepository;
            _dateTime = dateTime;
            _addOnRepository = addOnRepository;
            _preferenceRepository = preferenceRepository;
            _metrics = metrics;
            _trials = trials;
        }

        public async Task<bool> IsEnabledAsync(Guid businessId, string featureCode, CancellationToken ct = default)
        {
            var result = await GetAsync(businessId, featureCode, ct);
            if (!result.IsEnabled) _metrics?.RecordFeatureDenial();
            return result.IsEnabled;
        }

        public async Task<FeatureAccessResult> GetAsync(
            Guid businessId,
            string featureCode,
            CancellationToken ct = default)
        {
            var definition = await ResolveDefinitionAsync(featureCode, ct);

            if (definition is null || !definition.IsActive)
            {
                return new FeatureAccessResult
                {
                    Code = featureCode ?? string.Empty,
                    IsEnabled = false,
                    Source = FeatureSource.None
                };
            }

            var now = _dateTime.UtcNow;
            var isCore = IsCore(definition);

            // Kaynak katmanları düşükten yükseğe hesaplanır; yüksek katman kazanır.
            var hasAccess = false;
            var source = FeatureSource.None;
            int? quota = null;

            // 4. Core
            if (isCore)
            {
                hasAccess = true;
                source = FeatureSource.Core;
                quota = null;
            }

            // 3. Plan (Core özellikler plan matrisinden etkilenmez)
            var activeSubscription = await GetActiveSubscriptionAsync(businessId, now, ct);
            if (!isCore && activeSubscription is not null)
            {
                var planFeature = (await _planFeatureRepository.FindAsync(
                    p => p.PlanId == activeSubscription.PlanId
                        && p.FeatureId == definition.Id
                        && !p.IsDeleted,
                    ct)).FirstOrDefault();

                if (planFeature is not null)
                {
                    hasAccess = planFeature.IsEnabled;
                    source = FeatureSource.Plan;
                    quota = planFeature.IncludedQuota;
                }
            }

            // 2. Add-on
            if (!isCore && _addOnRepository is not null)
            {
                var addOns = await _addOnRepository.FindAsync(
                    a => a.BusinessId == businessId
                        && a.FeatureId == definition.Id
                        && a.Status == BusinessFeatureAddOnStatus.Active
                        && !a.IsDeleted,
                    ct);

                var activeAddOn = addOns
                    .Where(a => a.StartsAt <= now && (a.EndsAt is null || now < a.EndsAt.Value))
                    .OrderByDescending(a => a.StartsAt)
                    .FirstOrDefault();

                if (activeAddOn is not null)
                {
                    hasAccess = true;
                    source = FeatureSource.AddOn;
                    quota = definition.DefaultQuota.HasValue
                        ? (int)Math.Min(int.MaxValue, (long)definition.DefaultQuota.Value * Math.Max(1, activeAddOn.Quantity))
                        : null;
                }
            }

            FeatureTrial? trial = null;
            if (!hasAccess && !isCore && _trials != null)
            {
                trial = (await _trials.FindAsync(x => x.BusinessId == businessId && x.FeatureId == definition.Id &&
                    !x.IsDeleted && x.StartsAt <= now && x.EndsAt > now,ct)).SingleOrDefault();
                if (trial != null)
                {
                    hasAccess = true;
                    quota = trial.Quota;
                    source = FeatureSource.Trial;
                }
            }
            // 1. Override
            var overrides = await _overrideRepository.FindAsync(
                o => o.BusinessId == businessId && o.FeatureId == definition.Id && !o.IsDeleted,
                ct);

            var activeOverride = overrides
                .Where(o => o.IsActiveAt(now))
                .OrderByDescending(o => o.ValidFrom)
                .FirstOrDefault();

            if (!isCore && activeOverride is not null)
            {
                if (trial != null) { trial = null; quota = null; }
                hasAccess = activeOverride.IsEnabled;
                source = FeatureSource.Override;
                quota = activeOverride.QuotaOverride ?? quota;
            }

            var hasEntitlement = hasAccess;

            // İşletme tercihi yalnızca hakkı olan ve yapılandırılabilir opsiyonel
            // özellikte etkili olur; Core kapatılamaz.
            if (hasAccess && !isCore && definition.IsConfigurable && _preferenceRepository is not null)
            {
                var preferences = await _preferenceRepository.FindAsync(
                    p => p.BusinessId == businessId
                        && p.FeatureId == definition.Id
                        && !p.IsDeleted,
                    ct);

                var preference = preferences.FirstOrDefault();

                if (preference is not null && !preference.IsEnabled)
                {
                    hasAccess = false;
                    source = FeatureSource.Preference;
                }
            }

            var used = trial?.Used ?? await GetUsageAsync(businessId, definition.Id, ct);
            int? remaining = quota.HasValue ? Math.Max(0, quota.Value - used) : null;

            return new FeatureAccessResult
            {
                TrialId = trial?.Id,
                FeatureId = definition.Id,
                Code = definition.Code,
                Name = definition.Name,
                Kind = definition.Kind,
                IsEnabled = hasAccess,
                Source = hasAccess ? source : (source == FeatureSource.Preference || source == FeatureSource.Override
                    ? source
                    : FeatureSource.None),
                Quota = quota,
                Used = used,
                Remaining = remaining,
                IsConfigurable = definition.IsConfigurable && !isCore,
                CanDisable = hasEntitlement && definition.IsConfigurable && !isCore,
                Unit = definition.Unit
            };
        }

        public async Task<bool> TryReserveQuotaAsync(
            Guid businessId,
            string featureCode,
            int quantity,
            CancellationToken ct = default)
        {
            if (quantity < 0)
                return false;

            var access = await GetAsync(businessId, featureCode, ct);

            if (!access.IsEnabled || access.FeatureId == Guid.Empty)
                return false;

            if (access.Quota.HasValue && (long)access.Used + quantity > access.Quota.Value)
                return false;

            await RecordUsage(businessId, access, quantity, ct);
            _metrics?.RecordQuota(quantity);
            return true;
        }

        public async Task<Result> EnsureEnabledAsync(
            Guid businessId,
            string featureCode,
            CancellationToken ct = default)
        {
            var access = await GetAsync(businessId, featureCode, ct);
            if (!access.IsEnabled) _metrics?.RecordFeatureDenial();
            return access.IsEnabled
                ? Result.Success()
                : Result.Failure(FeatureErrors.NotEnabled(featureCode));
        }

        public async Task<Result> EnsureAndConsumeAsync(
            Guid businessId,
            string featureCode,
            int quantity = 1,
            CancellationToken ct = default)
        {
            if (quantity < 0)
                return Result.Failure(FeatureErrors.QuotaExceeded("Miktar negatif olamaz."));

            var access = await GetAsync(businessId, featureCode, ct);

            if (!access.IsEnabled || access.FeatureId == Guid.Empty)
                return Result.Failure(FeatureErrors.NotEnabled(featureCode));

            if (access.Quota.HasValue && (long)access.Used + quantity > access.Quota.Value)
                return Result.Failure(FeatureErrors.QuotaExceeded());

            await RecordUsage(businessId, access, quantity, ct);
            _metrics?.RecordQuota(quantity);
            return Result.Success();
        }

        private async Task RecordUsage(Guid businessId, FeatureAccessResult access, int quantity, CancellationToken ct)
        {
            if (access.TrialId is Guid id && _trials != null)
            {
                var trial = await _trials.GetByIdAsync(id,ct) ?? throw new InvalidOperationException("Deneme bulunamadı.");
                trial.Used = checked(trial.Used + quantity);
                return;
            }
            await UpsertUsageAsync(businessId, access.FeatureId, checked(access.Used + quantity), ct);
        }

        private async Task UpsertUsageAsync(
            Guid businessId,
            Guid featureId,
            int newTotal,
            CancellationToken ct)
        {
            var period = CurrentPeriod();

            var usage = (await _usageRepository.FindAsync(
                u => u.BusinessId == businessId
                    && u.FeatureId == featureId
                    && u.UsagePeriod == period
                    && !u.IsDeleted,
                ct)).FirstOrDefault();

            if (usage is null)
            {
                var newUsage = new FeatureUsage(businessId, featureId, period, newTotal);
                await _usageRepository.AddAsync(newUsage, ct);
            }
            else
            {
                usage.SetUsedQuantity(newTotal);
                await _usageRepository.UpdateAsync(usage, ct);
            }
        }

        private async Task<FeatureDefinition?> ResolveDefinitionAsync(
            string featureCode,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(featureCode))
                return null;

            var definitions = await _featureDefinitionRepository.FindAsync(
                d => d.Code == featureCode && !d.IsDeleted,
                ct);

            return definitions.FirstOrDefault();
        }

        private async Task<BusinessSubscription?> GetActiveSubscriptionAsync(
            Guid businessId,
            DateTime now,
            CancellationToken ct)
        {
            var subscriptions = await _subscriptionRepository.FindAsync(
                s => s.BusinessId == businessId && !s.IsDeleted,
                ct);

            return subscriptions.FirstOrDefault(s => s.IsActiveAt(now));
        }

        private async Task<int> GetUsageAsync(
            Guid businessId,
            Guid featureId,
            CancellationToken ct)
        {
            if (featureId == Guid.Empty)
                return 0;

            var period = CurrentPeriod();
            var usages = await _usageRepository.FindAsync(
                u => u.BusinessId == businessId
                    && u.FeatureId == featureId
                    && u.UsagePeriod == period
                    && !u.IsDeleted,
                ct);

            return usages.FirstOrDefault()?.UsedQuantity ?? 0;
        }

        private string CurrentPeriod()
        {
            var now = _dateTime.UtcNow;
            return $"{now.Year}-{now.Month:00}";
        }

        private static bool IsCore(FeatureDefinition definition)
            => definition.Kind == FeatureKind.Core
               || FeatureCodes.BasicDefaults.Contains(definition.Code);
    }
}
