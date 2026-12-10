using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Persistence.Context;
using Rezervise.Infrastructure.Persistence.SeedData;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Rezervise.Tests.Infrastructure;

/// <summary>
/// Demo seed'in yalnızca geliştirme/test ortamlarında çalıştığını ve boş bir
/// üretim veritabanında hiçbir demo hesabı oluşturmadığını doğrular.
/// </summary>
public class SeedEnvironmentPolicyTests
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("development", true)]
    [InlineData("Test", true)]
    [InlineData("test", true)]
    [InlineData("Production", false)]
    [InlineData("Staging", false)]
    [InlineData("", false)]
    public void ShouldSeed_ShouldOnlyAllowDevelopmentAndTest(string environmentName, bool expected)
    {
        Assert.Equal(expected, SeedEnvironmentPolicy.ShouldSeed(environmentName));
    }

    [Fact]
    public async Task ProductionStartup_ShouldNotCreateAnyDemoAccount()
    {
        await using var context = NewContext();

        await SeedOrchestrator.SeedAllAsync(context, NullLogger.Instance, "Production");

        Assert.Equal(0, await context.Users.CountAsync());
        Assert.Equal(0, await context.Businesses.CountAsync());
    }

    [Fact]
    public async Task ProductionStartup_ShouldNotCreateAdmin_WhenBootstrapIsNotConfigured()
    {
        await using var context = NewContext();
        var configuration = new ConfigurationBuilder().Build();

        await InitialAdminBootstrapper.EnsureCreatedAsync(
            context, configuration, NullLogger.Instance, "Production");

        Assert.Equal(0, await context.Users.CountAsync());
    }

    [Fact]
    public async Task ProductionStartup_ShouldCreateOneAuditedAdmin_WhenBootstrapIsConfigured()
    {
        await using var context = NewContext();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["InitialAdmin:FirstName"] = "Üretim",
                ["InitialAdmin:LastName"] = "Yönetici",
                ["InitialAdmin:Email"] = "prod-admin@example.com",
                ["InitialAdmin:PhoneNumber"] = "+905550000123",
                ["InitialAdmin:Password"] = "Strong!Pass9"
            })
            .Build();

        await InitialAdminBootstrapper.EnsureCreatedAsync(
            context, configuration, NullLogger.Instance, "Production");

        // İkinci çalıştırma idempotent olmalı: aynı yönetici tekrar oluşturulmaz.
        await InitialAdminBootstrapper.EnsureCreatedAsync(
            context, configuration, NullLogger.Instance, "Production");

        var user = Assert.Single(await context.Users.ToListAsync());
        Assert.Equal(EnumUserRole.SuperAdmin, user.Role);
        Assert.Equal("prod-admin@example.com", user.Email);
        Assert.True(user.IsEmailVerified);
        Assert.True(user.IsPhoneVerified);

        var audit = Assert.Single(await context.AdminAuditLogs.ToListAsync());
        Assert.Equal("InitialAdminProvisioned", audit.Action);
    }

    private static AppDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"seed-policy-{Guid.NewGuid():N}")
            .Options;

        return new AppDbContext(options);
    }
}
