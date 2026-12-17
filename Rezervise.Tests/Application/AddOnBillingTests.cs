using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Features.Capacity;
using Microsoft.Extensions.Configuration;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Features.Subscriptions.Commands.CancelFeatureAddOn;
using Rezervise.Application.Features.Subscriptions.Commands.ChangeAddOnQuantity;
using Rezervise.Application.Features.Subscriptions.Commands.ChangeSubscriptionPlan;
using Rezervise.Application.Features.Subscriptions.Commands.PurchaseFeatureAddOn;
using Rezervise.Application.Features.Subscriptions.Commands.PurchaseSubscription;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Services;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// P0-2 add-on fiyatlandırma, satın alma, iptal/iade, kota, plan kapsaması ve
/// dönem yenileme faturalama testleri.
/// </summary>
public class AddOnBillingTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 3, 10, 9, 0, 0, DateTimeKind.Utc);

    private sealed class FakePaymentProvider : IPaymentProvider
    {
        public string Name => "Masterpass";
        public bool IsConfigured { get; init; } = true;
        public PaymentProviderResult ChargeResult { get; init; } = PaymentProviderResult.Success("tx-1");
        public PaymentProviderResult RefundResult { get; init; } = PaymentProviderResult.Success("rf-1");
        public List<PaymentChargeRequest> Charges { get; } = new();
        public List<PaymentRefundRequest> Refunds { get; } = new();

        public Task<PaymentProviderResult> ChargeAsync(
            PaymentChargeRequest request, CancellationToken cancellationToken = default)
        {
            Charges.Add(request);
            return Task.FromResult(ChargeResult);
        }

        public Task<PaymentProviderResult> RefundAsync(
            PaymentRefundRequest request, CancellationToken cancellationToken = default)
        {
            Refunds.Add(request);
            return Task.FromResult(RefundResult);
        }
    }

    [Fact]
    public async Task Trial_OnceOnlyAndPackage_ChargesUncoveredLinesOnce()
    {
        using var s = new Set();
        using var db = new FakeUnitOfWork();
        await db.Repository<Business>().AddAsync(s.Business);
        await db.Repository<BusinessSubscription>().AddAsync(s.Subscription);
        await db.Repository<FeatureDefinition>().AddAsync(s.Feature);
        await db.Repository<FeaturePrice>().AddAsync(s.Price);
        var other=new FeatureDefinition(FeatureCodes.WhatsAppReminder,"WhatsApp",kind:FeatureKind.AddOn);
        await db.Repository<FeatureDefinition>().AddAsync(other);
        await db.Repository<PlanFeature>().AddAsync(new PlanFeature(s.Plan.Id,other.Id,true,25));
        var access=new FeatureAccessService(db.Repository<BusinessFeatureOverride>(),db.Repository<BusinessSubscription>(),
            db.Repository<PlanFeature>(),db.Repository<FeatureDefinition>(),db.Repository<FeatureUsage>(),s.Clock,
            db.Repository<BusinessFeatureAddOn>(),trials:db.Repository<FeatureTrial>());
        var handler=new OffersHandler(new CapacityScope(db,TestCurrentUserService.For(OwnerId,"BusinessOwner"),access),
            db,s.Clock,s.Provider,new ConfigurationBuilder().Build());
        var trial=new Offers(BusinessId,Trial:s.Feature.Code);
        Assert.True((await handler.Handle(trial,default)).IsSuccess);
        Assert.True((await handler.Handle(trial,default)).IsFailure);
        Assert.Empty(s.Provider.Charges);
        Assert.True((await access.EnsureAndConsumeAsync(BusinessId,s.Feature.Code,10)).IsSuccess);
        Assert.True((await access.EnsureAndConsumeAsync(BusinessId,s.Feature.Code,1)).IsFailure);
        s.Clock.UtcNow=Now.AddDays(7);
        Assert.False(await access.IsEnabledAsync(BusinessId,s.Feature.Code));
        Assert.True((await handler.Handle(trial,default)).IsFailure);
        var catalog=Assert.IsType<OfferList>((await handler.Handle(new Offers(BusinessId),default)).Value);
        var offer=catalog.Bundles.Single(x=>x.Code=="contact");
        Assert.Single(offer.Lines);
        Assert.Contains(other.Name,offer.Included);
        var buy=new Offers(BusinessId,Bundle:"contact",Order:new BundleOrder(offer.Version,true),Key:"package-1");
        Assert.True((await handler.Handle(buy with { Order=new BundleOrder("stale",true) },default)).IsFailure);
        Assert.True((await handler.Handle(buy,default)).IsSuccess);
        Assert.True((await handler.Handle(buy,default)).IsSuccess);
        Assert.Equal(offer.Total,Assert.Single(s.Provider.Charges).Amount);
        Assert.Single(db.RepositoryFor<BusinessFeatureAddOn>().Items);
        Assert.Single(db.RepositoryFor<SubscriptionPaymentLine>().Items);
    }

    private sealed class Set : IDisposable
    {
        public Business Business { get; } = TestData.NewBusiness(OwnerId, BusinessId);
        public SubscriptionPlan Plan { get; } = new("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 5);
        public SubscriptionPlanPrice PlanPrice { get; }
        public BusinessSubscription Subscription { get; }
        public FeatureDefinition Feature { get; } = new(
            FeatureCodes.SmsReminder, "SMS Hatırlatma", "SMS", FeatureKind.AddOn,
            FeatureUnit.Message, isConfigurable: true, defaultQuota: 500, sortOrder: 1);
        public FeaturePrice Price { get; }
        public FakeRepository<Business> Businesses { get; }
        public FakeRepository<SubscriptionPlan> Plans { get; }
        public FakeRepository<SubscriptionPlanPrice> PlanPrices { get; }
        public FakeRepository<BusinessSubscription> Subscriptions { get; }
        public FakeRepository<FeatureDefinition> Features { get; }
        public FakeRepository<FeaturePrice> Prices { get; }
        public FakeRepository<PlanFeature> PlanFeatures { get; }
        public FakeRepository<BusinessFeatureAddOn> AddOns { get; }
        public FakeRepository<SubscriptionPayment> Payments { get; }
        public FakeRepository<SubscriptionPaymentLine> Lines { get; }
        public FakeRepository<FeatureUsage> Usages { get; } = new();
        public FakePaymentProvider Provider { get; } = new();
        public StubDateTimeService Clock { get; } = new(Now);
        public FakeUnitOfWork UnitOfWork { get; } = new();
        public SubscriptionPricingService Pricing { get; }

        public Set(EnumBillingPeriod period = EnumBillingPeriod.Monthly)
        {
            PlanPrice = new SubscriptionPlanPrice(
                Plan.Id, period, 100m, 20m, Now.AddDays(-30));
            Price = new FeaturePrice(
                Feature.Id, EnumBillingPeriod.Monthly, 299m, 20m, Now.AddDays(-30));
            PlanFeatures = new FakeRepository<PlanFeature>();
            Subscriptions = new FakeRepository<BusinessSubscription>();
            Subscription = new BusinessSubscription(
                BusinessId, Plan.Id, Now.AddDays(-5), Now.AddMonths(1), period);
            Subscription.Activate(Now.AddDays(-5), Now.AddMonths(1));
            Subscriptions.AddAsync(Subscription).GetAwaiter().GetResult();

            Businesses = new FakeRepository<Business>(new[] { Business });
            Plans = new FakeRepository<SubscriptionPlan>(new[] { Plan });
            PlanPrices = new FakeRepository<SubscriptionPlanPrice>(new[] { PlanPrice });
            Features = new FakeRepository<FeatureDefinition>(new[] { Feature });
            Prices = new FakeRepository<FeaturePrice>(new[] { Price });
            AddOns = new FakeRepository<BusinessFeatureAddOn>();
            Payments = new FakeRepository<SubscriptionPayment>();
            Lines = new FakeRepository<SubscriptionPaymentLine>();
            Pricing = new SubscriptionPricingService(
                PlanPrices,
                new FakeRepository<SystemSetting>(),
                Subscriptions,
                Plans,
                new FakeRepository<Employee>());
        }

        public PurchaseFeatureAddOnCommandHandler PurchaseHandler(TestCurrentUserService? user = null)
            => new(
                Businesses, Subscriptions, Features, Prices, PlanFeatures, AddOns,
                Payments, Lines, Pricing, Provider,
                user ?? TestCurrentUserService.For(OwnerId, "BusinessOwner"),
                UnitOfWork, Clock);

        public CancelFeatureAddOnCommandHandler CancelHandler(TestCurrentUserService user)
            => new(
                Businesses, Subscriptions, Features, AddOns, Payments, Lines,
                Pricing, Provider, user, UnitOfWork, Clock);

        public void Dispose() { }
    }

    [Fact]
    public async Task Purchase_ReplayingKeyReusesOriginalInvoice()
    {
        using var s = new Set();
        var request = new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId, FeatureCode = FeatureCodes.SmsReminder, IdempotencyKey = "retry"
        };
        var handler = s.PurchaseHandler();
        var first = await handler.Handle(request,default);
        var retry = await handler.Handle(request,default);
        Assert.True(retry.IsSuccess,retry.Error?.Message);
        Assert.Equal(first.Value!.Payment.Id,retry.Value!.Payment.Id);
        request.Quantity = 2;
        Assert.True((await handler.Handle(request,default)).IsFailure);
        Assert.Single(s.AddOns.Items);
        Assert.Single(s.Payments.Items);
    }

    [Fact]
    public async Task Purchase_MismatchedPeriodDoesNotCharge()
    {
        using var s = new Set();
        var result = await s.PurchaseHandler().Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId, FeatureCode = FeatureCodes.SmsReminder,
            BillingPeriod = EnumBillingPeriod.Yearly
        }, CancellationToken.None);
        Assert.True(result.IsFailure);
        Assert.Empty(s.AddOns.Items);
        Assert.Empty(s.Payments.Items);
    }

    [Fact]
    public async Task Purchase_ShouldCreateActiveAddOnAndChargeWithVat()
    {
        using var s = new Set();

        var result = await s.PurchaseHandler().Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.SmsReminder,
            BillingPeriod = EnumBillingPeriod.Monthly,
            Quantity = 1
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var addOn = Assert.Single(s.AddOns.Items);
        Assert.Equal(BusinessFeatureAddOnStatus.Active, addOn.Status);
        Assert.Equal(299m, addOn.UnitNetAmount);
        Assert.Equal(20m, addOn.VatRate);
        Assert.Equal(358.80m, addOn.UnitGrossAmount);
        Assert.Equal(s.Subscription.CurrentPeriodEnd, addOn.EndsAt);
        Assert.Equal(OwnerId, addOn.PurchasedBy);

        var payment = Assert.Single(s.Payments.Items);
        Assert.Equal(EnumSubscriptionPaymentStatus.Paid, payment.Status);
        Assert.Equal(299m, payment.NetAmount);
        Assert.Equal(358.80m, payment.GrossAmount);

        var line = Assert.Single(s.Lines.Items);
        Assert.Equal(SubscriptionPaymentLineType.AddOn, line.LineType);
        Assert.Equal(s.Feature.Id, line.FeatureId);
        Assert.Equal(addOn.Id, line.BusinessFeatureAddOnId);
        Assert.Equal(299m, line.NetAmount);
        Assert.Equal(59.80m, line.VatAmount);
        Assert.Equal(358.80m, line.GrossAmount);

        var charge = Assert.Single(s.Provider.Charges);
        Assert.Equal(358.80m, charge.Amount);
    }

    [Fact]
    public async Task Purchase_WhenAlreadyActive_ShouldReturnAddonAlreadyActive()
    {
        using var s = new Set();
        var first = await s.PurchaseHandler().Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.SmsReminder
        }, CancellationToken.None);
        Assert.True(first.IsSuccess);

        var second = await s.PurchaseHandler().Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.SmsReminder
        }, CancellationToken.None);

        Assert.False(second.IsSuccess);
        Assert.Equal("ADDON_ALREADY_ACTIVE", second.Error!.Code);
        Assert.Single(s.AddOns.Items);
        Assert.Single(s.Provider.Charges);
    }

    [Fact]
    public async Task Purchase_WhenPlanAlreadyIncludesFeature_ShouldBeRejected()
    {
        using var s = new Set();
        await s.PlanFeatures.AddAsync(new PlanFeature(s.Plan.Id, s.Feature.Id, true, 500));

        var result = await s.PurchaseHandler().Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.SmsReminder
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("ADDON_ALREADY_ACTIVE", result.Error!.Code);
        Assert.Empty(s.AddOns.Items);
    }

    [Fact]
    public async Task Purchase_WhenFeatureNotSold_ShouldReturnAddonNotAvailable()
    {
        using var s = new Set();
        var core = new FeatureDefinition(FeatureCodes.AppointmentBasic, "Randevu", kind: FeatureKind.Core);
        await s.Features.AddAsync(core);

        var result = await s.PurchaseHandler().Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.AppointmentBasic
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("ADDON_NOT_AVAILABLE", result.Error!.Code);
    }

    [Fact]
    public async Task Purchase_WhenProviderFails_ShouldMarkPaymentFailedAndAddOnExpired()
    {
        using var s = new Set();
        var provider = new FakePaymentProvider
        {
            ChargeResult = PaymentProviderResult.Failure("DECLINED", "Kart reddedildi.")
        };
        var handler = new PurchaseFeatureAddOnCommandHandler(
            s.Businesses, s.Subscriptions, s.Features, s.Prices, s.PlanFeatures, s.AddOns,
            s.Payments, s.Lines, s.Pricing, provider,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"), s.UnitOfWork, s.Clock);

        var result = await handler.Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.SmsReminder
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        var addOn = Assert.Single(s.AddOns.Items);
        Assert.Equal(BusinessFeatureAddOnStatus.Expired, addOn.Status);
        var payment = Assert.Single(s.Payments.Items);
        Assert.Equal(EnumSubscriptionPaymentStatus.Failed, payment.Status);
    }

    [Fact]
    public async Task Purchase_CrossTenant_ShouldBeForbidden()
    {
        using var s = new Set();
        var otherOwner = TestCurrentUserService.For(Guid.NewGuid(), "BusinessOwner");

        var result = await s.PurchaseHandler(otherOwner).Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.SmsReminder
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.Empty(s.AddOns.Items);
    }

    [Fact]
    public async Task CancelByDefault_ShouldScheduleAtPeriodEndWithoutClosing()
    {
        using var s = new Set();
        var purchased = await s.PurchaseHandler().Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.SmsReminder
        }, CancellationToken.None);
        Assert.True(purchased.IsSuccess);

        var result = await s.CancelHandler(TestCurrentUserService.For(OwnerId, "BusinessOwner"))
            .Handle(new CancelFeatureAddOnCommand
            {
                BusinessId = BusinessId,
                AddOnId = purchased.Value!.AddOn.Id
            }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        var addOn = Assert.Single(s.AddOns.Items);
        Assert.True(addOn.CancelAtPeriodEnd);
        Assert.Equal(BusinessFeatureAddOnStatus.Active, addOn.Status);
        Assert.Equal(s.Subscription.CurrentPeriodEnd, addOn.EndsAt);

        var second = await s.CancelHandler(TestCurrentUserService.For(OwnerId, "BusinessOwner"))
            .Handle(new CancelFeatureAddOnCommand
            {
                BusinessId = BusinessId,
                AddOnId = addOn.Id
            }, CancellationToken.None);
        Assert.False(second.IsSuccess);
        Assert.Equal("ADDON_CANCEL_SCHEDULED", second.Error!.Code);
    }

    [Fact]
    public async Task CancelImmediate_ByNonAdmin_ShouldBeForbidden()
    {
        using var s = new Set();
        var purchased = await s.PurchaseHandler().Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.SmsReminder
        }, CancellationToken.None);

        var result = await s.CancelHandler(TestCurrentUserService.For(OwnerId, "BusinessOwner"))
            .Handle(new CancelFeatureAddOnCommand
            {
                BusinessId = BusinessId,
                AddOnId = purchased.Value!.AddOn.Id,
                Immediate = true
            }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public async Task CancelImmediate_ByAdmin_ShouldRefundProratedAndKeepOriginalAsRefundRecord()
    {
        using var s = new Set();
        var start = Now.AddDays(-10);
        var end = Now.AddDays(20);
        var addOn = new BusinessFeatureAddOn(
            BusinessId, s.Feature.Id, s.Price.Id, EnumBillingPeriod.Monthly, 1,
            299m, 20m, 358.80m, "TRY", start, end, OwnerId);
        await s.AddOns.AddAsync(addOn);

        var payment = new SubscriptionPayment(
            BusinessId, s.Subscription.Id, null, 299m, 20m, 358.80m, "TRY",
            EnumBillingPeriod.Monthly, start, end, "Masterpass");
        payment.MarkPaid("tx-orig", start);
        await s.Payments.AddAsync(payment);
        var line = new SubscriptionPaymentLine(
            payment.Id, SubscriptionPaymentLineType.AddOn, "SMS",
            1, 299m, 20m, s.Feature.Id, addOn.Id);
        await s.Lines.AddAsync(line);

        var result = await s.CancelHandler(TestCurrentUserService.For(Guid.NewGuid(), "Admin"))
            .Handle(new CancelFeatureAddOnCommand
            {
                BusinessId = BusinessId,
                AddOnId = addOn.Id,
                Immediate = true
            }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(BusinessFeatureAddOnStatus.Cancelled, addOn.Status);
        Assert.True(addOn.CancelAtPeriodEnd);

        var refund = Assert.Single(s.Payments.Items, p => p.IsRefund);
        Assert.Equal(payment.Id, refund.RefersToPaymentId);
        Assert.Equal(payment.Id, refund.RefersToPaymentId);
        Assert.True(refund.GrossAmount > 0);
        Assert.True(refund.GrossAmount < payment.GrossAmount);

        var refundLine = Assert.Single(s.Lines.Items, l => l.PaymentId == refund.Id);
        Assert.Equal(SubscriptionPaymentLineType.Proration, refundLine.LineType);
        Assert.Equal(addOn.Id, refundLine.BusinessFeatureAddOnId);

        var refundRequest = Assert.Single(s.Provider.Refunds);
        Assert.Equal(refund.GrossAmount, refundRequest.Amount);
    }

    [Fact]
    public async Task ChangeQuantity_MeteredAddOn_ShouldUpdateQuantity_NonMeteredRejected()
    {
        using var s = new Set();
        var purchased = await s.PurchaseHandler().Handle(new PurchaseFeatureAddOnCommand
        {
            BusinessId = BusinessId,
            FeatureCode = FeatureCodes.SmsReminder
        }, CancellationToken.None);
        var addOnId = purchased.Value!.AddOn.Id;

        var handler = new ChangeAddOnQuantityCommandHandler(
            s.Businesses, s.Features, s.AddOns,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"), s.UnitOfWork, s.Subscriptions, s.Payments, s.Lines, s.Provider, s.Clock);

        var result = await handler.Handle(new ChangeAddOnQuantityCommand
        {
            BusinessId = BusinessId,
            AddOnId = addOnId,
            Quantity = 3
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(3, s.AddOns.Items[0].Quantity);
        Assert.Equal(897m, result.Value!.TotalNetAmount);
        var adjustment = Assert.Single(s.Lines.Items.Where(l => l.LineType == SubscriptionPaymentLineType.Proration));
        Assert.InRange(adjustment.NetAmount, 1m, 597.99m);
        var reduce = new ChangeAddOnQuantityCommand { BusinessId = BusinessId, AddOnId = addOnId, Quantity = 1 };
        Assert.True((await handler.Handle(reduce, default)).IsSuccess);
        Assert.Equal(3, s.AddOns.Items[0].Quantity);
        Assert.Equal(1, s.AddOns.Items[0].NextQuantity);
        Assert.Equal(2, s.Provider.Charges.Count);
        s.AddOns.Items[0].RenewPeriod(Now.AddMonths(2));
        Assert.Equal(1, s.AddOns.Items[0].Quantity);

        // Metrik olmayan özellik için adet değiştirilemez.
        var nonMetered = new FeatureDefinition(
            FeatureCodes.AdvancedReporting, "Rapor", kind: FeatureKind.AddOn);
        await s.Features.AddAsync(nonMetered);
        var addOn2 = new BusinessFeatureAddOn(
            BusinessId, nonMetered.Id, s.Price.Id, EnumBillingPeriod.Monthly, 1,
            299m, 20m, 358.80m, "TRY", Now, Now.AddMonths(1), OwnerId);
        await s.AddOns.AddAsync(addOn2);

        var rejected = await handler.Handle(new ChangeAddOnQuantityCommand
        {
            BusinessId = BusinessId,
            AddOnId = addOn2.Id,
            Quantity = 2
        }, CancellationToken.None);
        Assert.False(rejected.IsSuccess);
    }

    [Fact]
    public async Task AddOnQuota_ShouldMultiplyDefaultQuotaByQuantity_AndExposeInFeatureAccess()
    {
        using var s = new Set();
        var addOn = new BusinessFeatureAddOn(
            BusinessId, s.Feature.Id, s.Price.Id, EnumBillingPeriod.Monthly, 2,
            299m, 20m, 358.80m, "TRY", Now.AddDays(-1), Now.AddMonths(1), OwnerId);
        await s.AddOns.AddAsync(addOn);
        var usages = new FakeRepository<FeatureUsage>();
        var access = new FeatureAccessService(
            new FakeRepository<BusinessFeatureOverride>(),
            s.Subscriptions,
            s.PlanFeatures,
            s.Features,
            usages,
            s.Clock,
            s.AddOns,
            new FakeRepository<BusinessFeaturePreference>());

        var result = await access.GetAsync(BusinessId, FeatureCodes.SmsReminder);

        Assert.True(result.IsEnabled);
        Assert.Equal(FeatureSource.AddOn, result.Source);
        Assert.Equal(1000, result.Quota);

        var consume = await access.EnsureAndConsumeAsync(BusinessId, FeatureCodes.SmsReminder, 1000);
        Assert.True(consume.IsSuccess);

        var over = await access.EnsureAndConsumeAsync(BusinessId, FeatureCodes.SmsReminder, 1);
        Assert.False(over.IsSuccess);
        Assert.Equal("FEATURE_QUOTA_EXCEEDED", over.Error!.Code);
    }

    [Fact]
    public async Task PlanChange_ToIncludedPlan_ShouldMarkAddOnCoveredByPlan()
    {
        using var s = new Set(EnumBillingPeriod.Yearly);
        var targetPlan = new SubscriptionPlan("Kurumsal", 500m, "TRY", EnumBillingPeriod.Yearly, maxEmployeeCount: 20);
        var targetPrice = new SubscriptionPlanPrice(
            targetPlan.Id, EnumBillingPeriod.Yearly, 500m, 20m, Now.AddDays(-30));
        await s.Plans.AddAsync(targetPlan);
        await s.PlanPrices.AddAsync(targetPrice);
        await s.PlanFeatures.AddAsync(new PlanFeature(targetPlan.Id, s.Feature.Id, true, 500));

        var addOn = new BusinessFeatureAddOn(
            BusinessId, s.Feature.Id, s.Price.Id, EnumBillingPeriod.Monthly, 1,
            299m, 20m, 358.80m, "TRY", Now.AddDays(-1), s.Subscription.CurrentPeriodEnd, OwnerId);
        await s.AddOns.AddAsync(addOn);

        var handler = new ChangeSubscriptionPlanCommandHandler(
            s.Businesses, s.Plans, s.Subscriptions, s.Payments, new FakeRepository<Employee>(),
            s.Pricing, s.Provider, TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            s.UnitOfWork, s.Clock, s.PlanFeatures, s.AddOns, s.Lines);

        var result = await handler.Handle(new ChangeSubscriptionPlanCommand
        {
            BusinessId = BusinessId,
            PlanId = targetPlan.Id,
            BillingPeriod = EnumBillingPeriod.Yearly
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(BusinessFeatureAddOnStatus.CoveredByPlan, addOn.Status);

        // Üst paketten alt pakete (yıllık, anında) dönünce kapsanmayan add-on yeniden Active olur.
        var lowerPlan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Yearly, maxEmployeeCount: 5);
        var lowerPrice = new SubscriptionPlanPrice(
            lowerPlan.Id, EnumBillingPeriod.Yearly, 100m, 20m, Now.AddDays(-30));
        await s.Plans.AddAsync(lowerPlan);
        await s.PlanPrices.AddAsync(lowerPrice);

        var downgrade = await handler.Handle(new ChangeSubscriptionPlanCommand
        {
            BusinessId = BusinessId,
            PlanId = lowerPlan.Id,
            BillingPeriod = EnumBillingPeriod.Yearly
        }, CancellationToken.None);

        Assert.True(downgrade.IsSuccess, downgrade.Error?.Message);
        Assert.Equal(BusinessFeatureAddOnStatus.Active, addOn.Status);
    }

    [Fact]
    public async Task Renewal_ShouldMergePlanAndActiveAddOnLinesInSinglePayment()
    {
        using var s = new Set();
        var addOn = new BusinessFeatureAddOn(
            BusinessId, s.Feature.Id, s.Price.Id, EnumBillingPeriod.Monthly, 1,
            299m, 20m, 358.80m, "TRY", Now.AddDays(-5), s.Subscription.CurrentPeriodEnd, OwnerId);
        await s.AddOns.AddAsync(addOn);

        var handler = new PurchaseSubscriptionCommandHandler(
            s.Businesses, s.Plans, s.Subscriptions, s.Payments, s.Pricing, s.Provider,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"), s.UnitOfWork, s.Clock,
            s.Lines, s.AddOns, s.Features);

        var result = await handler.Handle(new PurchaseSubscriptionCommand
        {
            BusinessId = BusinessId,
            PlanId = s.Plan.Id,
            BillingPeriod = EnumBillingPeriod.Monthly
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        var payment = Assert.Single(s.Payments.Items);
        Assert.Equal(399m, payment.NetAmount); // 100 plan + 299 add-on
        Assert.Equal(478.80m, payment.GrossAmount);
        var lines = s.Lines.Items.Where(l => l.PaymentId == payment.Id).ToList();
        Assert.Equal(2, lines.Count);
        Assert.Contains(lines, l => l.LineType == SubscriptionPaymentLineType.Plan);
        Assert.Contains(lines, l => l.LineType == SubscriptionPaymentLineType.AddOn);
        Assert.Equal(1, s.Provider.Charges.Count);
        Assert.Equal(s.Subscription.CurrentPeriodEnd, addOn.EndsAt);
    }

    [Fact]
    public async Task Pricing_CalculateTotals_ShouldApplyVatPerLineAndSumTotals()
    {
        using var s = new Set();
        var lines = new[]
        {
            new PriceBreakdown(100m, 20m, 20m, 120m, "TRY"),
            new PriceBreakdown(299m, 20m, 59.80m, 358.80m, "TRY"),
            new PriceBreakdown(99m, 10m, 9.90m, 108.90m, "TRY")
        };

        var totals = s.Pricing.CalculateTotals(lines, "TRY");

        Assert.Equal(498m, totals.NetAmount);
        Assert.Equal(89.70m, totals.VatAmount);
        Assert.Equal(587.70m, totals.GrossAmount);
        Assert.Equal("TRY", totals.Currency);
    }
}
