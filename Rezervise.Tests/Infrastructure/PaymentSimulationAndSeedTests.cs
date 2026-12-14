using Rezervise.Application.Common.Interfaces;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Persistence.Context;
using Rezervise.Infrastructure.Persistence.SeedData;
using Rezervise.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Rezervise.Tests.Infrastructure;

/// <summary>
/// Masterpass merchant bilgileri gelene kadar geliştirme/test ortamında ödeme
/// simülasyonunun başarılı döndüğünü ve seed işletmelerine 1 yıllık paket
/// tanımlandığını doğrular.
/// </summary>
public class PaymentSimulationAndSeedTests
{
    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Rezervise.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static MasterpassPaymentProvider NewProvider(string environmentName)
        => new(
            new ConfigurationBuilder().Build(),
            new StubHostEnvironment { EnvironmentName = environmentName },
            NullLogger<MasterpassPaymentProvider>.Instance);

    private static PaymentChargeRequest NewChargeRequest()
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Amount: 100m,
            Currency: "TRY",
            OrderReference: "TEST-1");

    private static AppDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"subscription-seed-{Guid.NewGuid():N}")
            .Options;

        return new AppDbContext(options);
    }

    // ===== Ödeme simülasyonu =====

    [Theory]
    [InlineData("Development")]
    [InlineData("Test")]
    [InlineData("test")]
    public async Task Charge_WhenCredentialsMissingInDemoEnvironment_ShouldSucceed(string environmentName)
    {
        var provider = NewProvider(environmentName);

        Assert.True(provider.IsConfigured);

        var charge = await provider.ChargeAsync(NewChargeRequest());
        var refund = await provider.RefundAsync(new PaymentRefundRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ProviderTransactionId: null,
            Amount: 50m,
            Currency: "TRY",
            OrderReference: "TEST-2"));

        Assert.True(charge.IsSuccess);
        Assert.True(refund.IsSuccess);
        Assert.StartsWith("SIM-", charge.TransactionId);
        Assert.StartsWith("SIM-", refund.TransactionId);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Charge_WhenCredentialsMissingOutsideDemoEnvironments_ShouldReturnNotConfigured(
        string environmentName)
    {
        var provider = NewProvider(environmentName);

        Assert.False(provider.IsConfigured);

        var charge = await provider.ChargeAsync(NewChargeRequest());

        Assert.False(charge.IsSuccess);
        Assert.Equal(PaymentProviderErrors.NotConfigured, charge.ErrorCode);
    }

    // ===== Seed: işletmelere 1 yıllık paket =====

    [Fact]
    public async Task Seed_ShouldAssignOneYearSubscriptionToEverySeededBusiness()
    {
        await using var context = NewContext();

        var business = TestData.NewBusiness(Guid.NewGuid(), BusinessSeed.Biz1Id);
        context.Businesses.Add(business);
        await context.SaveChangesAsync();

        await SubscriptionSeed.SeedAsync(context, NullLogger.Instance);

        var subscriptions = await context.BusinessSubscriptions
            .Where(s => s.BusinessId == business.Id)
            .ToListAsync();

        var subscription = Assert.Single(subscriptions);
        Assert.Equal(EnumBillingPeriod.Yearly, subscription.BillingPeriod);
        Assert.Equal(EnumSubscriptionStatus.Active, subscription.Status);
        Assert.Equal(SubscriptionSeed.CorporatePlanId, subscription.PlanId);
        Assert.True(subscription.IsActiveAt(DateTime.UtcNow));
        Assert.NotNull(subscription.CurrentPeriodEnd);
        Assert.InRange(
            subscription.CurrentPeriodEnd!.Value,
            DateTime.UtcNow.AddYears(1).AddDays(-1),
            DateTime.UtcNow.AddYears(1).AddDays(1));

        // Kurumsal yıllık fiyat: 14.990 + %20 KDV.
        Assert.Equal(17988m, subscription.LockedGrossAmount);
        Assert.Equal("TRY", subscription.Currency);
    }

    [Fact]
    public async Task Seed_ShouldBeIdempotent_ForBusinessSubscriptions()
    {
        await using var context = NewContext();

        var business = TestData.NewBusiness(Guid.NewGuid(), BusinessSeed.Biz1Id);
        context.Businesses.Add(business);
        await context.SaveChangesAsync();

        await SubscriptionSeed.SeedAsync(context, NullLogger.Instance);
        await SubscriptionSeed.SeedAsync(context, NullLogger.Instance);

        Assert.Equal(1, await context.BusinessSubscriptions.CountAsync());
        Assert.Equal(2, await context.SubscriptionPlans.CountAsync());
    }
}
