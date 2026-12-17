using Rezervise.Application.Common.Behaviors;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Features.Commands.SetFeaturePreference;
using Rezervise.Application.Features.Features.Queries.GetMyFeatures;
using Rezervise.Application.Features.Features.Queries.GetMyFeatureUsage;
using Rezervise.Application.Features.Inventory.Commands.CreateProduct;
using Rezervise.Application.Features.Subscriptions.Queries.GetAddOnCatalog;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Services;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// P0-3 feature gate, tercih, katalog, kullanÄ±m ve Ã§apraz kiracÄ± testleri.
/// </summary>
public class FeatureGateAndApiTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid EmployeeUserId = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 3, 10, 9, 0, 0, DateTimeKind.Utc);

    internal sealed class StubFeatureAccess : IFeatureAccessService
    {
        public bool Enabled { get; set; }
        public string? LastCode { get; private set; }

        public Task<bool> IsEnabledAsync(Guid businessId, string featureCode, CancellationToken ct = default)
        {
            LastCode = featureCode;
            return Task.FromResult(Enabled);
        }

        public Task<FeatureAccessResult> GetAsync(Guid businessId, string featureCode, CancellationToken ct = default)
            => Task.FromResult(new FeatureAccessResult
            {
                Code = featureCode,
                IsEnabled = Enabled,
                Source = Enabled ? FeatureSource.Plan : FeatureSource.None
            });

        public Task<bool> TryReserveQuotaAsync(Guid businessId, string featureCode, int quantity, CancellationToken ct = default)
            => Task.FromResult(Enabled);

        public Task<Result> EnsureEnabledAsync(Guid businessId, string featureCode, CancellationToken ct = default)
        {
            LastCode = featureCode;
            return Task.FromResult(Enabled
                ? Result.Success()
                : Result.Failure(FeatureErrors.NotEnabled(featureCode)));
        }

        public Task<Result> EnsureAndConsumeAsync(
            Guid businessId, string featureCode, int quantity = 1, CancellationToken ct = default)
            => EnsureEnabledAsync(businessId, featureCode, ct);
    }

    [Fact]
    public async Task FeatureGate_WhenDisabled_ShouldBlockBeforeHandlerWithoutSideEffects()
    {
        var access = new StubFeatureAccess { Enabled = false };
        var behavior = new FeatureGateBehavior<CreateProductCommand, Result<Guid>>(
            access, TestCurrentUserService.For(OwnerId, "BusinessOwner"));
        var handlerInvoked = false;

        var result = await behavior.Handle(
            new CreateProductCommand { BusinessId = BusinessId, Name = "Test" },
            _ => { handlerInvoked = true; return Task.FromResult(Result<Guid>.Success(Guid.NewGuid())); },
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("FEATURE_NOT_ENABLED", result.Error!.Code);
        Assert.False(handlerInvoked);
        Assert.Equal(FeatureCodes.StockManagement, access.LastCode);
    }

    [Fact]
    public async Task FeatureGate_WhenEnabled_ShouldInvokeHandler()
    {
        var access = new StubFeatureAccess { Enabled = true };
        var behavior = new FeatureGateBehavior<CreateProductCommand, Result<Guid>>(
            access, TestCurrentUserService.For(OwnerId, "BusinessOwner"));
        var expected = Guid.NewGuid();

        var result = await behavior.Handle(
            new CreateProductCommand { BusinessId = BusinessId, Name = "Test" },
            _ => Task.FromResult(Result<Guid>.Success(expected)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value);
    }

    [Fact]
    public async Task FeatureGate_ShouldBypassForAdmin()
    {
        var access = new StubFeatureAccess { Enabled = false };
        var behavior = new FeatureGateBehavior<CreateProductCommand, Result<Guid>>(
            access, TestCurrentUserService.For(Guid.NewGuid(), "Admin"));
        var invoked = false;

        var result = await behavior.Handle(
            new CreateProductCommand { BusinessId = BusinessId },
            _ => { invoked = true; return Task.FromResult(Result<Guid>.Success(Guid.NewGuid())); },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(invoked);
        Assert.Null(access.LastCode);
    }

    private sealed class Fixture
    {
        public Business Business { get; } = TestData.NewBusiness(OwnerId, BusinessId);
        public FeatureDefinition Core { get; } = new(
            FeatureCodes.AppointmentBasic, "Randevu Temel", kind: FeatureKind.Core,
            isConfigurable: false, groupName: "Randevu");
        public FeatureDefinition AddOn { get; } = new(
            FeatureCodes.SmsReminder, "SMS HatÄ±rlatma", "SMS", FeatureKind.AddOn,
            FeatureUnit.Message, true, 500, 2, "sms", "Ä°letiÅŸim");
        public FeatureDefinition OtherAddOn { get; } = new(
            FeatureCodes.AdvancedReporting, "GeliÅŸmiÅŸ Rapor", "Rapor", FeatureKind.AddOn,
            FeatureUnit.None, true, null, 3, "chart", "Analitik");
        public SubscriptionPlan Plan { get; } = new("BaÅŸlangÄ±Ã§", 100m, "TRY", EnumBillingPeriod.Monthly);
        public BusinessSubscription Subscription { get; }
        public FakeRepository<Business> Businesses { get; } = new();
        public FakeRepository<Employee> Employees { get; } = new();
        public FakeRepository<FeatureDefinition> Features { get; } = new();
        public FakeRepository<PlanFeature> PlanFeatures { get; } = new();
        public FakeRepository<BusinessSubscription> Subscriptions { get; } = new();
        public FakeRepository<BusinessFeatureAddOn> AddOns { get; } = new();
        public FakeRepository<BusinessFeatureOverride> Overrides { get; } = new();
        public FakeRepository<BusinessFeaturePreference> Preferences { get; } = new();
        public FakeRepository<FeatureUsage> Usages { get; } = new();
        public FakeRepository<FeaturePrice> Prices { get; } = new();
        public StubDateTimeService Clock { get; } = new(Now);
        public FakeUnitOfWork UnitOfWork { get; } = new();
        public FeatureAccessService Access { get; }

        public Fixture()
        {
            Subscription = new BusinessSubscription(
                BusinessId, Plan.Id, Now.AddDays(-2), Now.AddMonths(1));
            Subscription.Activate(Now.AddDays(-2), Now.AddMonths(1));
            Businesses.AddAsync(Business).GetAwaiter().GetResult();
            Features.AddAsync(Core).GetAwaiter().GetResult();
            Features.AddAsync(AddOn).GetAwaiter().GetResult();
            Features.AddAsync(OtherAddOn).GetAwaiter().GetResult();
            PlanFeatures.AddAsync(new PlanFeature(Plan.Id, Core.Id, true)).GetAwaiter().GetResult();
            Subscriptions.AddAsync(Subscription).GetAwaiter().GetResult();

            var employee = TestData.NewEmployee(BusinessId);
            employee.LinkToUser(TestData.NewUser(EmployeeUserId));
            Employees.AddAsync(employee).GetAwaiter().GetResult();

            var smsPrice = new FeaturePrice(
                AddOn.Id, EnumBillingPeriod.Monthly, 299m, 20m, Now.AddDays(-1));
            var smsYearly = new FeaturePrice(
                AddOn.Id, EnumBillingPeriod.Yearly, 2990m, 20m, Now.AddDays(-1));
            Prices.AddAsync(smsPrice).GetAwaiter().GetResult();
            Prices.AddAsync(smsYearly).GetAwaiter().GetResult();

            var addOn = new BusinessFeatureAddOn(
                BusinessId, AddOn.Id, smsPrice.Id, EnumBillingPeriod.Monthly, 1,
                299m, 20m, 358.80m, "TRY", Now.AddDays(-1), Now.AddMonths(1), OwnerId);
            AddOns.AddAsync(addOn).GetAwaiter().GetResult();

            Access = new FeatureAccessService(
                Overrides, Subscriptions, PlanFeatures, Features, Usages, Clock, AddOns, Preferences);
        }

        public GetMyFeaturesQueryHandler FeaturesHandler(ICurrentUserService user)
            => new(Businesses, Employees, Features, AddOns, Access, user, Clock);

        public SetFeaturePreferenceCommandHandler PreferenceHandler(ICurrentUserService user)
            => new(Businesses, Employees, Features, Preferences, Access, user, UnitOfWork);

        public GetMyFeatureUsageQueryHandler UsageHandler(ICurrentUserService user)
            => new(Businesses, Employees, Features, Usages, Access, user, Clock);

        public GetAddOnCatalogQueryHandler CatalogHandler(ICurrentUserService user)
            => new(Businesses, Features, Prices, Subscriptions, PlanFeatures, AddOns, user, Clock, Employees);
    }

    [Fact]
    public async Task GetMyFeatures_ShouldReturnCoreLockedAndAddOnQuota()
    {
        var f = new Fixture();
        var handler = f.FeaturesHandler(TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(new GetMyFeaturesQuery { BusinessId = BusinessId }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(3, result.Value!.Count);

        var core = result.Value!.Single(x => x.Code == FeatureCodes.AppointmentBasic);
        Assert.True(core.IsEnabled);
        Assert.Equal(FeatureSource.Core, core.Source);
        Assert.False(core.CanDisable);

        var sms = result.Value!.Single(x => x.Code == FeatureCodes.SmsReminder);
        Assert.True(sms.IsEnabled);
        Assert.Equal(FeatureSource.AddOn, sms.Source);
        Assert.Equal(500, sms.Quota!.Included);
        Assert.NotNull(sms.AddOn);
        Assert.Equal(299m, sms.AddOn!.UnitNetAmount);
    }

    [Fact]
    public async Task GetMyFeatures_EmployeeCanRead_CrossTenantForbidden()
    {
        var f = new Fixture();

        var employeeResult = await f.FeaturesHandler(TestCurrentUserService.For(EmployeeUserId, "Employee"))
            .Handle(new GetMyFeaturesQuery { BusinessId = BusinessId }, CancellationToken.None);
        Assert.True(employeeResult.IsSuccess, employeeResult.Error?.Message);

        var stranger = await f.FeaturesHandler(TestCurrentUserService.For(Guid.NewGuid(), "BusinessOwner"))
            .Handle(new GetMyFeaturesQuery { BusinessId = BusinessId }, CancellationToken.None);
        Assert.False(stranger.IsSuccess);
        Assert.Equal("FORBIDDEN", stranger.Error!.Code);
    }

    [Fact]
    public async Task SetPreference_Core_ShouldReturnCoreImmutable()
    {
        var f = new Fixture();
        var handler = f.PreferenceHandler(TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(new SetFeaturePreferenceCommand
        {
            BusinessId = BusinessId,
            Code = FeatureCodes.AppointmentBasic,
            Enabled = false
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("FEATURE_CORE_IMMUTABLE", result.Error!.Code);
        Assert.Empty(f.Preferences.Items);
    }

    [Fact]
    public async Task SetPreference_NoEntitlement_ShouldBeForbidden()
    {
        var f = new Fixture();
        var handler = f.PreferenceHandler(TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(new SetFeaturePreferenceCommand
        {
            BusinessId = BusinessId,
            Code = FeatureCodes.AdvancedReporting,
            Enabled = true
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("FEATURE_NOT_ENABLED", result.Error!.Code);
    }

    [Fact]
    public async Task SetPreference_ByEmployee_ShouldBeForbidden_OwnerCanDisableAndReEnable()
    {
        var f = new Fixture();
        var employeeHandler = f.PreferenceHandler(TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var forbidden = await employeeHandler.Handle(new SetFeaturePreferenceCommand
        {
            BusinessId = BusinessId,
            Code = FeatureCodes.SmsReminder,
            Enabled = false
        }, CancellationToken.None);
        Assert.False(forbidden.IsSuccess);
        Assert.Equal("FORBIDDEN", forbidden.Error!.Code);

        var ownerHandler = f.PreferenceHandler(TestCurrentUserService.For(OwnerId, "BusinessOwner"));
        var disabled = await ownerHandler.Handle(new SetFeaturePreferenceCommand
        {
            BusinessId = BusinessId,
            Code = FeatureCodes.SmsReminder,
            Enabled = false
        }, CancellationToken.None);
        Assert.True(disabled.IsSuccess, disabled.Error?.Message);
        Assert.False(disabled.Value!.IsEnabled);
        Assert.False(await f.Access.IsEnabledAsync(BusinessId, FeatureCodes.SmsReminder));

        // Faturalama etkilenmez: add-on kaydÄ± aktif kalÄ±r.
        Assert.Single(f.AddOns.Items, a => a.Status == BusinessFeatureAddOnStatus.Active);

        var enabled = await ownerHandler.Handle(new SetFeaturePreferenceCommand
        {
            BusinessId = BusinessId,
            Code = FeatureCodes.SmsReminder,
            Enabled = true
        }, CancellationToken.None);
        Assert.True(enabled.IsSuccess);
        Assert.True(enabled.Value!.IsEnabled);
    }

    [Fact]
    public async Task Catalog_ShouldExposeMonthlyYearlyVatAndPurchasedState()
    {
        var f = new Fixture();
        var handler = f.CatalogHandler(TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(new GetAddOnCatalogQuery { BusinessId = BusinessId }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(2, result.Value!.Count);

        var sms = result.Value!.Single(x => x.Code == FeatureCodes.SmsReminder);
        Assert.Equal(299m, sms.MonthlyPrice!.NetAmount);
        Assert.Equal(358.80m, sms.MonthlyPrice.GrossAmount);
        Assert.Equal(2990m, sms.YearlyPrice!.NetAmount);
        Assert.Equal(3588m, sms.YearlyPrice.GrossAmount);
        Assert.True(sms.Purchased);
        Assert.Equal(500, sms.DefaultQuota);

        var report = result.Value!.Single(x => x.Code == FeatureCodes.AdvancedReporting);
        Assert.False(report.Purchased);
        Assert.Null(report.MonthlyPrice);

        var employee = await handler.Handle(new GetAddOnCatalogQuery { BusinessId = BusinessId }, CancellationToken.None);
        Assert.True(employee.IsSuccess);
    }

    [Fact]
    public async Task Usage_ShouldSumMeteredUsageForPeriod_AndRejectBadFormat()
    {
        var f = new Fixture();
        await f.Usages.AddAsync(new FeatureUsage(
            BusinessId, f.AddOn.Id, "2026-03", usedQuantity: 120));
        await f.Usages.AddAsync(new FeatureUsage(
            BusinessId, f.AddOn.Id, "2026-03", usedQuantity: 30));
        var handler = f.UsageHandler(TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(new GetMyFeatureUsageQuery
        {
            BusinessId = BusinessId,
            Period = "2026-03"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        var sms = result.Value!.Single(x => x.Code == FeatureCodes.SmsReminder);
        Assert.Equal(150, sms.Used);
        Assert.Equal("2026-03", sms.Period);

        var bad = await handler.Handle(new GetMyFeatureUsageQuery
        {
            BusinessId = BusinessId,
            Period = "mart"
        }, CancellationToken.None);
        Assert.False(bad.IsSuccess);
    }
}
