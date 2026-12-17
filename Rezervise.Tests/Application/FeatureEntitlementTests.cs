using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Infrastructure.Persistence.Context;
using Rezervise.Infrastructure.Persistence.SeedData;
using Rezervise.Infrastructure.Services;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// P0-1 entitlement kurallari: oncelik matrisi, tercih davranisi, core
/// dokunulmazligi, kota tuketimi, suresi dolmus override ve seed idempotentligi.
/// </summary>
public class FeatureEntitlementTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc);

    private static readonly FeatureDefinition CoreDefinition =
        new(FeatureCodes.AppointmentBasic, "Randevu", kind: FeatureKind.Core, isConfigurable: false);

    private static readonly FeatureDefinition SmsDefinition =
        new(FeatureCodes.SmsReminder, "SMS", kind: FeatureKind.AddOn, unit: FeatureUnit.Message,
            isConfigurable: true, defaultQuota: 500);

    private static readonly FeatureDefinition ReportingDefinition =
        new(FeatureCodes.AdvancedReporting, "Rapor", kind: FeatureKind.AddOn, isConfigurable: true);

    private static readonly FeatureDefinition WaitlistDefinition =
        new(FeatureCodes.WaitlistAutomation, "Bekleme", kind: FeatureKind.AddOn, isConfigurable: true);

    private static readonly FeatureDefinition StockDefinition =
        new(FeatureCodes.StockManagement, "Stok", kind: FeatureKind.AddOn, isConfigurable: true);

    private static FeatureAccessService NewSut(
        FakeRepository<BusinessFeatureOverride>? overrides = null,
        FakeRepository<BusinessSubscription>? subscriptions = null,
        FakeRepository<PlanFeature>? planFeatures = null,
        FakeRepository<FeatureDefinition>? definitions = null,
        FakeRepository<FeatureUsage>? usages = null,
        FakeRepository<BusinessFeatureAddOn>? addOns = null,
        FakeRepository<BusinessFeaturePreference>? preferences = null)
        => new(
            overrides ?? new FakeRepository<BusinessFeatureOverride>(),
            subscriptions ?? new FakeRepository<BusinessSubscription>(),
            planFeatures ?? new FakeRepository<PlanFeature>(),
            definitions ?? new FakeRepository<FeatureDefinition>(new[]
            {
                CoreDefinition, SmsDefinition, ReportingDefinition, WaitlistDefinition, StockDefinition
            }),
            usages ?? new FakeRepository<FeatureUsage>(),
            new StubDateTimeService(Now),
            addOns,
            preferences);

    private static BusinessSubscription NewActiveSubscription(Guid planId)
        => new(BusinessId, planId, Now.AddDays(-10), Now.AddDays(20));

    private static BusinessFeatureAddOn NewActiveAddOn(
        FeatureDefinition feature,
        int quantity = 1,
        Guid? priceId = null,
        BusinessFeatureAddOnStatus status = BusinessFeatureAddOnStatus.Active)
        => new(
            BusinessId,
            feature.Id,
            priceId ?? Guid.NewGuid(),
            EnumBillingPeriod.Monthly,
            quantity,
            299m,
            20m,
            358.8m,
            "TRY",
            Now.AddDays(-5),
            Now.AddDays(20),
            OwnerId,
            status);

    // ===== Oncelik matrisi: Override > AddOn > Plan > Core > None =====

    [Fact]
    public async Task Core_DenyOverrideCannotDisableAppointments()
    {
        var overrides = new FakeRepository<BusinessFeatureOverride>(new[] {
            new BusinessFeatureOverride(BusinessId,CoreDefinition.Id,false,null,Now.AddDays(-1),null,"Test",OwnerId)
        });
        var result = await NewSut(overrides:overrides).GetAsync(BusinessId,CoreDefinition.Code);
        Assert.True(result.IsEnabled);
        Assert.Equal(FeatureSource.Core,result.Source);
    }

    [Fact]
    public async Task Priority_OverrideWinsOverAddOnAndPlan()
    {
        var plan = new SubscriptionPlan("Ust", 1000m, "TRY", EnumBillingPeriod.Monthly);
        var subscription = new FakeRepository<BusinessSubscription>(new[] { NewActiveSubscription(plan.Id) });
        var planFeatures = new FakeRepository<PlanFeature>(new[]
        {
            new PlanFeature(plan.Id, SmsDefinition.Id, true, 500)
        });
        var addOns = new FakeRepository<BusinessFeatureAddOn>(new[] { NewActiveAddOn(SmsDefinition, 2) });
        var overrides = new FakeRepository<BusinessFeatureOverride>(new[]
        {
            new BusinessFeatureOverride(
                BusinessId, SmsDefinition.Id, isEnabled: false, quotaOverride: 750,
                validFrom: Now.AddDays(-1), validUntil: null, reason: "Test", grantedBy: OwnerId)
        });

        var result = await NewSut(overrides, subscription, planFeatures, addOns: addOns)
            .GetAsync(BusinessId, FeatureCodes.SmsReminder);

        Assert.False(result.IsEnabled);
        Assert.Equal(FeatureSource.Override, result.Source);
        Assert.Equal(750, result.Quota);
    }

    [Fact]
    public async Task Priority_AddOnWinsOverPlanAndQuotaMultipliesByQuantity()
    {
        var plan = new SubscriptionPlan("Ust", 1000m, "TRY", EnumBillingPeriod.Monthly);
        var subscription = new FakeRepository<BusinessSubscription>(new[] { NewActiveSubscription(plan.Id) });
        var planFeatures = new FakeRepository<PlanFeature>(new[]
        {
            new PlanFeature(plan.Id, SmsDefinition.Id, true, 500)
        });
        var addOns = new FakeRepository<BusinessFeatureAddOn>(new[] { NewActiveAddOn(SmsDefinition, 2) });

        var result = await NewSut(subscriptions: subscription, planFeatures: planFeatures, addOns: addOns)
            .GetAsync(BusinessId, FeatureCodes.SmsReminder);

        Assert.True(result.IsEnabled);
        Assert.Equal(FeatureSource.AddOn, result.Source);
        Assert.Equal(1000, result.Quota);
        Assert.Equal(1000, result.Remaining);
        Assert.True(result.CanDisable);
    }

    [Fact]
    public async Task Priority_PlanWinsOverNoneAndProvidesQuota()
    {
        var plan = new SubscriptionPlan("Ust", 1000m, "TRY", EnumBillingPeriod.Monthly);
        var subscription = new FakeRepository<BusinessSubscription>(new[] { NewActiveSubscription(plan.Id) });
        var planFeatures = new FakeRepository<PlanFeature>(new[]
        {
            new PlanFeature(plan.Id, WaitlistDefinition.Id, true, null)
        });

        var result = await NewSut(subscriptions: subscription, planFeatures: planFeatures)
            .GetAsync(BusinessId, FeatureCodes.WaitlistAutomation);

        Assert.True(result.IsEnabled);
        Assert.Equal(FeatureSource.Plan, result.Source);
        Assert.Null(result.Quota);
    }

    [Fact]
    public async Task Priority_CoreEnabledWithoutSubscriptionAndCannotDisable()
    {
        var result = await NewSut().GetAsync(BusinessId, FeatureCodes.AppointmentBasic);

        Assert.True(result.IsEnabled);
        Assert.Equal(FeatureSource.Core, result.Source);
        Assert.False(result.CanDisable);
        Assert.False(result.IsConfigurable);
    }

    [Fact]
    public async Task Priority_NoEntitlementReturnsDisabledNone()
    {
        var result = await NewSut().GetAsync(BusinessId, FeatureCodes.WaitlistAutomation);

        Assert.False(result.IsEnabled);
        Assert.Equal(FeatureSource.None, result.Source);
        Assert.False(result.CanDisable);
    }

    [Fact]
    public async Task ExpiredOverrideIsIgnored()
    {
        var plan = new SubscriptionPlan("Ust", 1000m, "TRY", EnumBillingPeriod.Monthly);
        var subscription = new FakeRepository<BusinessSubscription>(new[] { NewActiveSubscription(plan.Id) });
        var planFeatures = new FakeRepository<PlanFeature>(new[]
        {
            new PlanFeature(plan.Id, ReportingDefinition.Id, true, null)
        });
        var overrides = new FakeRepository<BusinessFeatureOverride>(new[]
        {
            new BusinessFeatureOverride(
                BusinessId, ReportingDefinition.Id, isEnabled: false, quotaOverride: null,
                validFrom: Now.AddDays(-30), validUntil: Now.AddDays(-1),
                reason: "Suresi dolmus", grantedBy: OwnerId)
        });

        var result = await NewSut(overrides, subscription, planFeatures)
            .GetAsync(BusinessId, FeatureCodes.AdvancedReporting);

        Assert.True(result.IsEnabled);
        Assert.Equal(FeatureSource.Plan, result.Source);
    }

    // ===== Tercih (preference) davranisi =====

    [Fact]
    public async Task Preference_CanDisableOptionalEntitledFeature()
    {
        var plan = new SubscriptionPlan("Ust", 1000m, "TRY", EnumBillingPeriod.Monthly);
        var subscription = new FakeRepository<BusinessSubscription>(new[] { NewActiveSubscription(plan.Id) });
        var planFeatures = new FakeRepository<PlanFeature>(new[]
        {
            new PlanFeature(plan.Id, ReportingDefinition.Id, true, null)
        });
        var preferences = new FakeRepository<BusinessFeaturePreference>(new[]
        {
            new BusinessFeaturePreference(BusinessId, ReportingDefinition.Id, false, OwnerId)
        });

        var result = await NewSut(subscriptions: subscription, planFeatures: planFeatures, preferences: preferences)
            .GetAsync(BusinessId, FeatureCodes.AdvancedReporting);

        Assert.False(result.IsEnabled);
        Assert.Equal(FeatureSource.Preference, result.Source);
        Assert.True(result.CanDisable);
    }

    [Fact]
    public async Task Preference_DoesNotGrantFeatureWithoutEntitlement()
    {
        var preferences = new FakeRepository<BusinessFeaturePreference>(new[]
        {
            new BusinessFeaturePreference(BusinessId, StockDefinition.Id, true, OwnerId)
        });

        var result = await NewSut(preferences: preferences)
            .GetAsync(BusinessId, FeatureCodes.StockManagement);

        Assert.False(result.IsEnabled);
        Assert.Equal(FeatureSource.None, result.Source);
    }

    [Fact]
    public async Task Preference_CannotDisableCoreFeature()
    {
        // Domain kurali: core icin IsEnabled=false kaydi olusturulamaz.
        Assert.Throws<DomainException>(() =>
            new BusinessFeaturePreference(BusinessId, CoreDefinition.Id, false, OwnerId, FeatureKind.Core));

        var preferences = new FakeRepository<BusinessFeaturePreference>(new[]
        {
            new BusinessFeaturePreference(BusinessId, CoreDefinition.Id, true, OwnerId, FeatureKind.Core)
        });

        var result = await NewSut(preferences: preferences)
            .GetAsync(BusinessId, FeatureCodes.AppointmentBasic);

        Assert.True(result.IsEnabled);
        Assert.Equal(FeatureSource.Core, result.Source);
    }

    [Fact]
    public async Task Preference_IsIgnoredForNonConfigurableAddOn()
    {
        var nonConfigurable = new FeatureDefinition(
            "LOCKED_ADDON", "Kilitli", kind: FeatureKind.AddOn, isConfigurable: false);
        var definitions = new FakeRepository<FeatureDefinition>(new[] { nonConfigurable });
        var plan = new SubscriptionPlan("Ust", 1000m, "TRY", EnumBillingPeriod.Monthly);
        var subscription = new FakeRepository<BusinessSubscription>(new[] { NewActiveSubscription(plan.Id) });
        var planFeatures = new FakeRepository<PlanFeature>(new[]
        {
            new PlanFeature(plan.Id, nonConfigurable.Id, true, null)
        });
        var preferences = new FakeRepository<BusinessFeaturePreference>(new[]
        {
            new BusinessFeaturePreference(BusinessId, nonConfigurable.Id, false, OwnerId)
        });

        var result = await NewSut(
                subscriptions: subscription,
                planFeatures: planFeatures,
                definitions: definitions,
                preferences: preferences)
            .GetAsync(BusinessId, "LOCKED_ADDON");

        Assert.True(result.IsEnabled);
        Assert.Equal(FeatureSource.Plan, result.Source);
    }

    // ===== Kota =====

    [Fact]
    public async Task Quota_EnsureAndConsume_ConsumesAndRejectsOverQuota()
    {
        var plan = new SubscriptionPlan("Ust", 1000m, "TRY", EnumBillingPeriod.Monthly);
        var subscription = new FakeRepository<BusinessSubscription>(new[] { NewActiveSubscription(plan.Id) });
        var planFeatures = new FakeRepository<PlanFeature>(new[]
        {
            new PlanFeature(plan.Id, SmsDefinition.Id, true, 3)
        });
        var usages = new FakeRepository<FeatureUsage>();
        var sut = NewSut(subscriptions: subscription, planFeatures: planFeatures, usages: usages);

        var ok = await sut.EnsureAndConsumeAsync(BusinessId, FeatureCodes.SmsReminder, 2);
        var over = await sut.EnsureAndConsumeAsync(BusinessId, FeatureCodes.SmsReminder, 2);

        Assert.True(ok.IsSuccess);
        Assert.False(over.IsSuccess);
        Assert.Equal("FEATURE_QUOTA_EXCEEDED", over.Error!.Code);
        var usage = Assert.Single(usages.Items);
        Assert.Equal(2, usage.UsedQuantity);
        Assert.Equal("2026-11", usage.UsagePeriod);

        var next = await sut.EnsureAndConsumeAsync(BusinessId, FeatureCodes.SmsReminder, 1);
        Assert.True(next.IsSuccess);
        Assert.Equal(3, Assert.Single(usages.Items).UsedQuantity);
    }

    [Fact]
    public async Task Quota_EnsureEnabled_ReturnsFeatureNotEnabledWhenDisabled()
    {
        var sut = NewSut();

        var result = await sut.EnsureEnabledAsync(BusinessId, FeatureCodes.WaitlistAutomation);

        Assert.False(result.IsSuccess);
        Assert.Equal("FEATURE_NOT_ENABLED", result.Error!.Code);
    }

    [Fact]
    public async Task Quota_TryReserveReturnsFalseWithoutMutatingUsageWhenExceeded()
    {
        var plan = new SubscriptionPlan("Ust", 1000m, "TRY", EnumBillingPeriod.Monthly);
        var subscription = new FakeRepository<BusinessSubscription>(new[] { NewActiveSubscription(plan.Id) });
        var planFeatures = new FakeRepository<PlanFeature>(new[]
        {
            new PlanFeature(plan.Id, SmsDefinition.Id, true, 3)
        });
        var usages = new FakeRepository<FeatureUsage>(new[]
        {
            new FeatureUsage(BusinessId, SmsDefinition.Id, "2026-11", 3)
        });
        var sut = NewSut(subscriptions: subscription, planFeatures: planFeatures, usages: usages);

        Assert.False(await sut.TryReserveQuotaAsync(BusinessId, FeatureCodes.SmsReminder, 1));
        Assert.Equal(3, Assert.Single(usages.Items).UsedQuantity);
    }

    // ===== Seed =====

    private static AppDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"feature-seed-{Guid.NewGuid():N}")
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public async Task Seed_IsIdempotent_CreatesDefinitionsPricesPlanMatrixAndLegacyOverrides()
    {
        await using var context = NewContext();

        var business = TestData.NewBusiness(Guid.NewGuid(), BusinessSeed.Biz1Id);
        context.Businesses.Add(business);
        await context.SaveChangesAsync();

        await SubscriptionSeed.SeedAsync(context, NullLogger.Instance);
        var definitionsAfterFirst = await context.FeatureDefinitions.CountAsync();
        var pricesAfterFirst = await context.FeaturePrices.CountAsync();
        var planFeaturesAfterFirst = await context.PlanFeatures.CountAsync();
        var overridesAfterFirst = await context.BusinessFeatureOverrides.CountAsync();
        var newcomer = TestData.NewBusiness(Guid.NewGuid());
        context.Businesses.Add(newcomer);
        await context.SaveChangesAsync();

        await SubscriptionSeed.SeedAsync(context, NullLogger.Instance);

        Assert.Equal(definitionsAfterFirst, await context.FeatureDefinitions.CountAsync());
        Assert.Equal(pricesAfterFirst, await context.FeaturePrices.CountAsync());
        Assert.Equal(planFeaturesAfterFirst, await context.PlanFeatures.CountAsync());
        Assert.Equal(overridesAfterFirst, await context.BusinessFeatureOverrides.CountAsync());

        // 10 core + 17 add-on = 27 tanim; 17 * 2 donem = 34 fiyat.
        Assert.Equal(27, definitionsAfterFirst);
        Assert.Equal(34, pricesAfterFirst);

        var sms = await context.FeatureDefinitions.SingleAsync(d => d.Code == FeatureCodes.SmsReminder);
        Assert.Equal(FeatureKind.AddOn, sms.Kind);
        Assert.Equal(FeatureUnit.Message, sms.Unit);
        Assert.Equal(500, sms.DefaultQuota);
        Assert.Equal("İletişim", sms.GroupName);

        var smsPrices = await context.FeaturePrices
            .Where(p => p.FeatureId == sms.Id)
            .ToListAsync();
        Assert.Equal(2, smsPrices.Count);
        var monthly = smsPrices.Single(p => p.BillingPeriod == EnumBillingPeriod.Monthly);
        var yearly = smsPrices.Single(p => p.BillingPeriod == EnumBillingPeriod.Yearly);
        Assert.Equal(299m, monthly.NetAmount);
        Assert.Equal(20m, monthly.VatRate);
        Assert.Equal(358.8m, monthly.GrossAmount);
        Assert.Equal(2990m, yearly.NetAmount);
        Assert.Equal(3588m, yearly.GrossAmount);

        var starterPlan = await context.SubscriptionPlans
            .SingleAsync(p => p.Id == SubscriptionSeed.StarterPlanId);
        var corporatePlan = await context.SubscriptionPlans
            .SingleAsync(p => p.Id == SubscriptionSeed.CorporatePlanId);

        var starterFeatures = await context.PlanFeatures
            .Where(p => p.PlanId == starterPlan.Id && !p.IsDeleted)
            .ToListAsync();
        Assert.Equal(10, starterFeatures.Count);

        var corporateFeatures = await context.PlanFeatures
            .Where(p => p.PlanId == corporatePlan.Id && !p.IsDeleted)
            .ToListAsync();
        Assert.Equal(13, corporateFeatures.Count);

        var corporateSms = corporateFeatures.Single(p => p.FeatureId == sms.Id);
        Assert.Equal(500, corporateSms.IncludedQuota);

        // Legacy override: her business icin tum legacy premium kodlari, 12 ay.
        var overrides = await context.BusinessFeatureOverrides
            .Where(o => o.BusinessId == business.Id && !o.IsDeleted)
            .ToListAsync();
        Assert.Equal(FeatureCodes.LegacyPremiumCodes.Length, overrides.Count);
        Assert.All(overrides, o =>
        {
            Assert.True(o.IsEnabled);
            Assert.Equal("Legacy grandfathered", o.Reason);
            Assert.True(o.ValidUntil > DateTime.UtcNow.AddMonths(11));
            Assert.True(o.ValidUntil < DateTime.UtcNow.AddMonths(13));
        });
    }
}
