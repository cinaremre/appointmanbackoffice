using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.ExtendSubscriptionTrial;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.SetSubscriptionPlanPrice;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.TriggerPriceChangeNotification;
using Rezervise.Application.Features.Subscriptions.Commands.CancelMySubscription;
using Rezervise.Application.Features.Subscriptions.Commands.PurchaseSubscription;
using Rezervise.Application.Features.Subscriptions.Commands.RequestSubscriptionRefund;
using Rezervise.Application.Features.Subscriptions.Queries.GetAvailableSubscriptionPlans;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Services;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Abonelik akışları: satın alma, trial, iptal, iade, fiyat yönetimi,
/// trial uzatma ve fiyat değişikliği bildirimi. Sağlayıcı yokken ödeme
/// akışının çökmeden hata kodu döndürdüğü de burada doğrulanır.
/// </summary>
public class SubscriptionBillingTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 3, 10, 9, 0, 0, DateTimeKind.Utc);

    // ===== Fakes =====

    private sealed class FakePaymentProvider : IPaymentProvider
    {
        public string Name => "Masterpass";
        public bool IsConfigured { get; init; }

        public PaymentProviderResult ChargeResult { get; init; } = PaymentProviderResult.NotConfigured();
        public PaymentProviderResult RefundResult { get; init; } = PaymentProviderResult.NotConfigured();

        public List<PaymentChargeRequest> Charges { get; } = new();
        public List<PaymentRefundRequest> Refunds { get; } = new();

        public Task<PaymentProviderResult> ChargeAsync(
            PaymentChargeRequest request,
            CancellationToken cancellationToken = default)
        {
            Charges.Add(request);
            return Task.FromResult(ChargeResult);
        }

        public Task<PaymentProviderResult> RefundAsync(
            PaymentRefundRequest request,
            CancellationToken cancellationToken = default)
        {
            Refunds.Add(request);
            return Task.FromResult(RefundResult);
        }
    }

    private sealed class FakePushQueue : IPushQueue
    {
        public List<PushMessage> Messages { get; } = new();

        public Task<bool> EnqueueAsync(PushMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.FromResult(true);
        }
    }

    private static (Business business, SubscriptionPlan plan, SubscriptionPlanPrice price)
        NewPricedSetup(EnumBillingPeriod period = EnumBillingPeriod.Monthly)
    {
        var business = TestData.NewBusiness(OwnerId);
        var plan = new SubscriptionPlan("Başlangıç", 100m, "TRY", period);

        var price = new SubscriptionPlanPrice(
            plan.Id, period, netAmount: 100m, vatRate: 20m, validFrom: Now.AddDays(-10));

        return (business, plan, price);
    }

    private static SubscriptionPricingService NewPricing(
        FakeRepository<SubscriptionPlanPrice> priceRepository,
        FakeRepository<SystemSetting>? settings = null)
        => new(priceRepository, settings ?? new FakeRepository<SystemSetting>());

    // ===== Satın alma =====

    [Fact]
    public async Task Purchase_WhenProviderNotConfigured_ShouldFailWithoutThrowing()
    {
        var (business, plan, price) = NewPricedSetup();

        var subscriptions = new FakeRepository<BusinessSubscription>();
        var payments = new FakeRepository<SubscriptionPayment>();
        var provider = new FakePaymentProvider { IsConfigured = false };

        var sut = new PurchaseSubscriptionCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<SubscriptionPlan>(new[] { plan }),
            subscriptions,
            payments,
            NewPricing(new FakeRepository<SubscriptionPlanPrice>(new[] { price })),
            provider,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            new FakeUnitOfWork(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new PurchaseSubscriptionCommand
        {
            BusinessId = business.Id,
            PlanId = plan.Id,
            BillingPeriod = EnumBillingPeriod.Monthly
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("PROVIDER_NOT_CONFIGURED", result.Error!.Code);

        var payment = Assert.Single(payments.Items);
        Assert.Equal(EnumSubscriptionPaymentStatus.Failed, payment.Status);

        var subscription = Assert.Single(subscriptions.Items);
        Assert.Equal(EnumSubscriptionStatus.Expired, subscription.Status);
        Assert.Single(provider.Charges);
    }

    [Fact]
    public async Task Purchase_WithTrial_ShouldStartTrialWithoutPayment()
    {
        var (business, plan, _) = NewPricedSetup();

        var subscriptions = new FakeRepository<BusinessSubscription>();
        var payments = new FakeRepository<SubscriptionPayment>();

        var settings = new FakeRepository<SystemSetting>(new[]
        {
            new SystemSetting(SubscriptionPricingService.DefaultTrialDaysKey, "30")
        });

        var sut = new PurchaseSubscriptionCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<SubscriptionPlan>(new[] { plan }),
            subscriptions,
            payments,
            NewPricing(new FakeRepository<SubscriptionPlanPrice>(), settings),
            new FakePaymentProvider { IsConfigured = false },
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            new FakeUnitOfWork(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new PurchaseSubscriptionCommand
        {
            BusinessId = business.Id,
            PlanId = plan.Id,
            BillingPeriod = EnumBillingPeriod.Monthly,
            UseTrial = true
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.True(result.Value!.StartedTrial);
        Assert.Null(result.Value.Payment);
        Assert.Equal(EnumSubscriptionStatus.Trial, result.Value.Subscription.Status);
        Assert.Equal(Now.AddDays(30), result.Value.Subscription.TrialEndsAt);
        Assert.Empty(payments.Items);
    }

    [Fact]
    public async Task Purchase_WhenProviderSucceeds_ShouldLockPriceAndQueueInvoice()
    {
        var (business, plan, price) = NewPricedSetup();

        var payments = new FakeRepository<SubscriptionPayment>();
        var provider = new FakePaymentProvider
        {
            IsConfigured = true,
            ChargeResult = PaymentProviderResult.Success("tx-42")
        };

        var sut = new PurchaseSubscriptionCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<SubscriptionPlan>(new[] { plan }),
            new FakeRepository<BusinessSubscription>(),
            payments,
            NewPricing(new FakeRepository<SubscriptionPlanPrice>(new[] { price })),
            provider,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            new FakeUnitOfWork(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new PurchaseSubscriptionCommand
        {
            BusinessId = business.Id,
            PlanId = plan.Id
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var payment = Assert.Single(payments.Items);
        Assert.Equal(EnumSubscriptionPaymentStatus.Paid, payment.Status);
        Assert.Equal(EnumInvoiceStatus.Pending, payment.InvoiceStatus);
        Assert.Equal(120m, payment.GrossAmount);

        Assert.Equal(100m, result.Value!.Subscription.NetAmount);
        Assert.Equal(120m, result.Value.Subscription.GrossAmount);
    }

    // ===== Planlar =====

    [Fact]
    public async Task GetAvailablePlans_ShouldReturnPriceBreakdown()
    {
        var (_, plan, price) = NewPricedSetup();

        var sut = new GetAvailableSubscriptionPlansQueryHandler(
            new FakeRepository<SubscriptionPlan>(new[] { plan }),
            new FakeRepository<SubscriptionPlanPrice>(new[] { price }),
            NewPricing(new FakeRepository<SubscriptionPlanPrice>(new[] { price })),
            new StubDateTimeService(Now));

        var result = await sut.Handle(
            new GetAvailableSubscriptionPlansQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var offer = Assert.Single(result.Value!);
        Assert.Equal(plan.Id, offer.PlanId);
        Assert.Equal(100m, offer.NetAmount);
        Assert.Equal(20m, offer.VatAmount);
        Assert.Equal(120m, offer.GrossAmount);
        Assert.Equal("TRY", offer.Currency);
    }

    // ===== İptal =====

    [Fact]
    public async Task CancelMySubscription_ShouldStopAtPeriodEnd()
    {
        var (business, plan, _) = NewPricedSetup();

        var subscription = new BusinessSubscription(
            business.Id, plan.Id, Now, Now.AddMonths(1), EnumBillingPeriod.Monthly);
        subscription.Activate(Now, Now.AddMonths(1));

        var sut = new CancelMySubscriptionCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<BusinessSubscription>(new[] { subscription }),
            new FakeRepository<SubscriptionPlan>(new[] { plan }),
            NewPricing(new FakeRepository<SubscriptionPlanPrice>()),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            new FakeUnitOfWork(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(
            new CancelMySubscriptionCommand { BusinessId = business.Id }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(EnumSubscriptionStatus.Cancelled, result.Value!.Status);
        Assert.Equal(Now.AddMonths(1), result.Value.CancelEffectiveAt);
        Assert.True(result.Value.HasAccess);
    }

    // ===== İade =====

    [Fact]
    public async Task Refund_WhenOnlyMonthlyPaymentExists_ShouldBeRejected()
    {
        var (business, plan, _) = NewPricedSetup();

        var subscription = new BusinessSubscription(
            business.Id, plan.Id, Now, Now.AddMonths(1), EnumBillingPeriod.Monthly);
        subscription.Activate(Now, Now.AddMonths(1));

        var payment = new SubscriptionPayment(
            business.Id, subscription.Id, null, 100m, 20m, 120m, "TRY",
            EnumBillingPeriod.Monthly, Now, Now.AddMonths(1), "Masterpass");
        payment.MarkPaid("tx-1", Now);

        var sut = new RequestSubscriptionRefundCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<BusinessSubscription>(new[] { subscription }),
            new FakeRepository<SubscriptionPayment>(new[] { payment }),
            NewPricing(new FakeRepository<SubscriptionPlanPrice>()),
            new FakePaymentProvider { IsConfigured = true },
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            new FakeUnitOfWork(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new RequestSubscriptionRefundCommand
        {
            BusinessId = business.Id
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("REFUND_NOT_ALLOWED", result.Error!.Code);
    }

    // ===== Trial uzatma =====

    [Fact]
    public async Task ExtendTrial_ShouldWriteExtensionAndAudit()
    {
        var planId = Guid.NewGuid();
        var subscription = new BusinessSubscription(BusinessId, planId, Now);
        subscription.StartTrial(Now.AddDays(14));

        var extensions = new FakeRepository<SubscriptionTrialExtension>();
        var audit = new TestAdminAuditSink();

        var sut = new ExtendSubscriptionTrialCommandHandler(
            new FakeRepository<BusinessSubscription>(new[] { subscription }),
            extensions,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(Guid.NewGuid(), "Admin"),
            audit,
            new TestAdminAuditContext(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new ExtendSubscriptionTrialCommand
        {
            SubscriptionId = subscription.Id,
            Days = 15,
            Reason = "Müşteri talebi"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(Now.AddDays(29), result.Value!.NewTrialEndsAt);

        var extension = Assert.Single(extensions.Items);
        Assert.Equal(15, extension.ExtendedDays);
        Assert.Equal("Müşteri talebi", extension.Reason);

        var entry = Assert.Single(audit.Entries);
        Assert.Equal("TrialExtended", entry.Action);
        Assert.Equal(BusinessId, entry.BusinessId);
    }

    [Fact]
    public async Task ExtendTrial_WithoutReason_ShouldReturnRequiresReason()
    {
        var subscription = new BusinessSubscription(BusinessId, Guid.NewGuid(), Now);
        subscription.StartTrial(Now.AddDays(14));

        var sut = new ExtendSubscriptionTrialCommandHandler(
            new FakeRepository<BusinessSubscription>(new[] { subscription }),
            new FakeRepository<SubscriptionTrialExtension>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(Guid.NewGuid(), "Admin"),
            new TestAdminAuditSink(),
            new TestAdminAuditContext(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new ExtendSubscriptionTrialCommand
        {
            SubscriptionId = subscription.Id,
            Days = 10,
            Reason = " "
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("TRIAL_EXTENSION_REQUIRES_REASON", result.Error!.Code);
    }

    // ===== Fiyat yönetimi =====

    [Fact]
    public async Task SetPrice_FromGross_ShouldDeriveNetAndAudit()
    {
        var plan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly);
        var prices = new FakeRepository<SubscriptionPlanPrice>();
        var audit = new TestAdminAuditSink();

        var sut = new SetSubscriptionPlanPriceCommandHandler(
            new FakeRepository<SubscriptionPlan>(new[] { plan }),
            prices,
            NewPricing(prices),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(Guid.NewGuid(), "Admin"),
            audit,
            new TestAdminAuditContext(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new SetSubscriptionPlanPriceCommand
        {
            PlanId = plan.Id,
            BillingPeriod = EnumBillingPeriod.Monthly,
            GrossAmount = 240m,
            VatRate = 20m,
            ValidFrom = Now,
            Reason = "Yeni fiyat"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var price = Assert.Single(prices.Items);
        Assert.Equal(200m, price.NetAmount);
        Assert.Equal(240m, price.GrossAmount);
        Assert.Single(audit.Entries);
    }

    [Fact]
    public async Task SetPrice_WhenPeriodOverlaps_ShouldReturnOverlapCode()
    {
        var plan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly);

        var existing = new SubscriptionPlanPrice(
            plan.Id, EnumBillingPeriod.Monthly, 100m, 20m, Now.AddDays(-10));

        var prices = new FakeRepository<SubscriptionPlanPrice>(new[] { existing });

        var sut = new SetSubscriptionPlanPriceCommandHandler(
            new FakeRepository<SubscriptionPlan>(new[] { plan }),
            prices,
            NewPricing(prices),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(Guid.NewGuid(), "Admin"),
            new TestAdminAuditSink(),
            new TestAdminAuditContext(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new SetSubscriptionPlanPriceCommand
        {
            PlanId = plan.Id,
            BillingPeriod = EnumBillingPeriod.Monthly,
            NetAmount = 150m,
            VatRate = 20m,
            ValidFrom = Now
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("PRICE_PERIOD_OVERLAP", result.Error!.Code);
        Assert.Single(prices.Items);
    }

    // ===== Fiyat değişikliği bildirimi =====

    [Fact]
    public async Task PriceChangeNotification_ShouldNotifyAffectedMonthlySubscribers()
    {
        var plan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly);
        var business = TestData.NewBusiness(OwnerId);

        var subscription = new BusinessSubscription(
            business.Id, plan.Id, Now.AddDays(-5), Now.AddDays(25), EnumBillingPeriod.Monthly);
        subscription.Activate(Now.AddDays(-5), Now.AddDays(25));

        var deviceToken = new DeviceToken(
            OwnerId, new string('a', 50), EnumDevicePlatform.Android, Now);

        var notifications = new FakeRepository<Notification>();
        var pushQueue = new FakePushQueue();
        var audit = new TestAdminAuditSink();

        var sut = new TriggerPriceChangeNotificationCommandHandler(
            new FakeRepository<SubscriptionPlan>(new[] { plan }),
            new FakeRepository<BusinessSubscription>(new[] { subscription }),
            new FakeRepository<Business>(new[] { business }),
            notifications,
            new FakeRepository<DeviceToken>(new[] { deviceToken }),
            pushQueue,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(Guid.NewGuid(), "Admin"),
            audit,
            new TestAdminAuditContext(),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new TriggerPriceChangeNotificationCommand
        {
            PlanId = plan.Id,
            BillingPeriod = EnumBillingPeriod.Monthly
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(1, result.Value!.AffectedSubscriptionCount);
        Assert.Equal(1, result.Value.NotifiedSubscriptionCount);

        var notification = Assert.Single(notifications.Items);
        Assert.Contains("Yıllık", notification.Message);

        var push = Assert.Single(pushQueue.Messages);
        Assert.Equal("subscription.price_change", push.Data["type"]);
        Assert.Single(audit.Entries);
    }
}
