using Rezervise.Application.Features.Admin.AppUpdates.Commands.UpsertAppUpdatePolicy;
using Rezervise.Application.Features.Admin.AppUpdates.Queries.GetAdminAppUpdatePolicies;
using Rezervise.Application.Features.AppUpdates.Queries.GetAppUpdateCheck;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Mobil uygulama sürüm kuralları: platform bazlı karar matrisi,
/// doğrulama kuralları ve backoffice upsert akışı.
/// </summary>
public class AppUpdatePolicyTests
{
    private const string PlayStoreUrl = "https://play.google.com/store/apps/details?id=com.rezervise";
    private const string AppStoreUrl = "https://apps.apple.com/tr/app/rezervise/id123456789";

    private static AppUpdatePolicy AndroidPolicy(bool isActive = true)
        => new(
            "android",
            minVersion: "2.0.0",
            latestVersion: "2.1.0",
            storeUrl: PlayStoreUrl,
            forceMessage: "Zorunlu güncelleme gerekli.",
            optionalMessage: "Yeni sürüm mevcut.",
            isActive: isActive);

    // ===== Public update-check karar matrisi =====

    [Fact]
    public async Task UpdateCheck_ShouldReturnNone_WhenRuleMissing()
    {
        var sut = new GetAppUpdateCheckQueryHandler(new FakeRepository<AppUpdatePolicy>());

        var result = await sut.Handle(
            new GetAppUpdateCheckQuery { Platform = "android", Version = "1.0.0" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("none", result.Value!.Action);
        Assert.Equal("android", result.Value.Platform);
        Assert.Equal("1.0.0", result.Value.CurrentVersion);
        Assert.Equal(string.Empty, result.Value.MinVersion);
        Assert.Equal(string.Empty, result.Value.LatestVersion);
        Assert.Equal(string.Empty, result.Value.StoreUrl);
        Assert.Equal(string.Empty, result.Value.Message);
    }

    [Fact]
    public async Task UpdateCheck_ShouldReturnNone_WhenRuleInactive()
    {
        var sut = new GetAppUpdateCheckQueryHandler(
            new FakeRepository<AppUpdatePolicy>(new[] { AndroidPolicy(isActive: false) }));

        var result = await sut.Handle(
            new GetAppUpdateCheckQuery { Platform = "android", Version = "1.0.0" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("none", result.Value!.Action);
        Assert.Equal(string.Empty, result.Value.Message);
        Assert.Equal(PlayStoreUrl, result.Value.StoreUrl);
        Assert.Equal("2.0.0", result.Value.MinVersion);
        Assert.Equal("2.1.0", result.Value.LatestVersion);
    }

    [Theory]
    [InlineData("1.0.0")]
    [InlineData("1.9.9")]
    public async Task UpdateCheck_ShouldReturnForce_WhenVersionBelowMin(string version)
    {
        var sut = new GetAppUpdateCheckQueryHandler(
            new FakeRepository<AppUpdatePolicy>(new[] { AndroidPolicy() }));

        var result = await sut.Handle(
            new GetAppUpdateCheckQuery { Platform = "android", Version = version },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("force", result.Value!.Action);
        Assert.Equal("Zorunlu güncelleme gerekli.", result.Value.Message);
        Assert.Equal(PlayStoreUrl, result.Value.StoreUrl);
        Assert.Equal(version, result.Value.CurrentVersion);
    }

    [Theory]
    [InlineData("2.0.0")]
    [InlineData("2.0.9")]
    [InlineData("2.0.99")]
    public async Task UpdateCheck_ShouldReturnOptional_WhenVersionBetweenMinAndLatest(string version)
    {
        var sut = new GetAppUpdateCheckQueryHandler(
            new FakeRepository<AppUpdatePolicy>(new[] { AndroidPolicy() }));

        var result = await sut.Handle(
            new GetAppUpdateCheckQuery { Platform = "android", Version = version },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("optional", result.Value!.Action);
        Assert.Equal("Yeni sürüm mevcut.", result.Value.Message);
        Assert.Equal(PlayStoreUrl, result.Value.StoreUrl);
    }

    [Theory]
    [InlineData("2.1.0")]
    [InlineData("2.1.1")]
    [InlineData("3.0.0")]
    public async Task UpdateCheck_ShouldReturnNone_WhenVersionAtOrAboveLatest(string version)
    {
        var sut = new GetAppUpdateCheckQueryHandler(
            new FakeRepository<AppUpdatePolicy>(new[] { AndroidPolicy() }));

        var result = await sut.Handle(
            new GetAppUpdateCheckQuery { Platform = "android", Version = version },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("none", result.Value!.Action);
        Assert.Equal(string.Empty, result.Value.Message);
        Assert.Equal(PlayStoreUrl, result.Value.StoreUrl);
    }

    [Fact]
    public async Task UpdateCheck_ShouldKeepPlatformsIndependent()
    {
        var ios = new AppUpdatePolicy(
            "ios",
            minVersion: "3.0.0",
            latestVersion: "3.1.0",
            storeUrl: AppStoreUrl,
            forceMessage: "iOS zorunlu.",
            optionalMessage: "iOS önerilen.",
            isActive: true);

        var sut = new GetAppUpdateCheckQueryHandler(
            new FakeRepository<AppUpdatePolicy>(new[] { ios, AndroidPolicy() }));

        var iosResult = await sut.Handle(
            new GetAppUpdateCheckQuery { Platform = "ios", Version = "1.0.0" },
            CancellationToken.None);
        var androidResult = await sut.Handle(
            new GetAppUpdateCheckQuery { Platform = "android", Version = "1.0.0" },
            CancellationToken.None);

        Assert.True(iosResult.IsSuccess);
        Assert.Equal("force", iosResult.Value!.Action);
        Assert.Equal(AppStoreUrl, iosResult.Value.StoreUrl);
        Assert.Equal("iOS zorunlu.", iosResult.Value.Message);

        Assert.True(androidResult.IsSuccess);
        Assert.Equal("force", androidResult.Value!.Action);
        Assert.Equal(PlayStoreUrl, androidResult.Value.StoreUrl);
        Assert.Equal("Zorunlu güncelleme gerekli.", androidResult.Value.Message);
    }

    [Theory]
    [InlineData("windows")]
    [InlineData("")]
    [InlineData("  ")]
    public async Task UpdateCheck_ShouldFailValidation_WhenPlatformInvalid(string platform)
    {
        var sut = new GetAppUpdateCheckQueryHandler(new FakeRepository<AppUpdatePolicy>());

        var result = await sut.Handle(
            new GetAppUpdateCheckQuery { Platform = platform, Version = "1.0.0" },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("VALIDATION_ERROR", result.Error!.Code);
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData("1.0.0.0")]
    [InlineData("v1.0.0")]
    [InlineData("1.a.0")]
    [InlineData("")]
    public async Task UpdateCheck_ShouldFailValidation_WhenVersionInvalid(string version)
    {
        var sut = new GetAppUpdateCheckQueryHandler(
            new FakeRepository<AppUpdatePolicy>(new[] { AndroidPolicy() }));

        var result = await sut.Handle(
            new GetAppUpdateCheckQuery { Platform = "android", Version = version },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("VALIDATION_ERROR", result.Error!.Code);
    }

    // ===== Domain doğrulama =====

    [Fact]
    public void Policy_ShouldNormalizePlatformAndTrimFields()
    {
        var policy = new AppUpdatePolicy(
            " ANDROID ",
            " 2.0.0 ",
            " 2.1.0 ",
            " https://example.com/store ",
            " zorunlu ",
            " opsiyonel ",
            isActive: true);

        Assert.Equal(AppUpdateRules.Android, policy.Platform);
        Assert.Equal("2.0.0", policy.MinVersion);
        Assert.Equal("2.1.0", policy.LatestVersion);
        Assert.Equal("https://example.com/store", policy.StoreUrl);
        Assert.Equal("zorunlu", policy.ForceMessage);
        Assert.Equal("opsiyonel", policy.OptionalMessage);
    }

    [Theory]
    [InlineData("windows")]
    [InlineData("")]
    public void Policy_ShouldRejectInvalidPlatform(string platform)
    {
        Assert.Throws<DomainException>(() => new AppUpdatePolicy(
            platform, "1.0.0", "1.0.0", PlayStoreUrl, null, null, true));
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData("1.0.0.0")]
    [InlineData("1.x.0")]
    public void Policy_ShouldRejectInvalidVersionFormat(string version)
    {
        Assert.Throws<DomainException>(() => new AppUpdatePolicy(
            "android", version, "2.0.0", PlayStoreUrl, null, null, true));
    }

    [Fact]
    public void Policy_ShouldRejectMinVersionGreaterThanLatest()
    {
        Assert.Throws<DomainException>(() => new AppUpdatePolicy(
            "android", "2.1.0", "2.0.0", PlayStoreUrl, null, null, true));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-url")]
    [InlineData("ftp://example.com/store")]
    public void Policy_ShouldRequireHttpStoreUrl(string storeUrl)
    {
        Assert.Throws<DomainException>(() => new AppUpdatePolicy(
            "android", "1.0.0", "2.0.0", storeUrl, null, null, true));
    }

    [Fact]
    public void CompareVersions_ShouldCompareNumericallyPerPart()
    {
        Assert.True(AppUpdateRules.CompareVersions("1.10.0", "1.9.9") > 0);
        Assert.True(AppUpdateRules.CompareVersions("1.0.0", "1.0.1") < 0);
        Assert.Equal(0, AppUpdateRules.CompareVersions("2.0.0", "2.0.0"));
    }

    // ===== Backoffice yönetim uçları =====

    [Fact]
    public async Task AdminUpsert_ShouldCreateThenUpdateSamePlatformRule()
    {
        var repository = new FakeRepository<AppUpdatePolicy>();
        var unitOfWork = new FakeUnitOfWork();
        var audit = new TestAdminAuditSink();
        var sut = new UpsertAppUpdatePolicyCommandHandler(
            repository,
            unitOfWork,
            TestCurrentUserService.For(Guid.NewGuid(), "PlatformAdmin"),
            audit,
            new TestAdminAuditContext());

        var created = await sut.Handle(new UpsertAppUpdatePolicyCommand
        {
            Platform = "android",
            MinVersion = "1.0.0",
            LatestVersion = "1.1.0",
            StoreUrl = PlayStoreUrl,
            ForceMessage = "Zorunlu",
            OptionalMessage = "Önerilen",
            IsActive = true,
            Reason = "İlk kural"
        }, CancellationToken.None);

        Assert.True(created.IsSuccess, created.Error?.Message);
        Assert.Equal("android", created.Value!.Platform);
        Assert.Single(repository.Items);
        Assert.Equal(1, unitOfWork.SaveCount);

        var updated = await sut.Handle(new UpsertAppUpdatePolicyCommand
        {
            Platform = "android",
            MinVersion = "1.5.0",
            LatestVersion = "1.8.0",
            StoreUrl = PlayStoreUrl,
            ForceMessage = "Yeni zorunlu",
            OptionalMessage = "Yeni önerilen",
            IsActive = false
        }, CancellationToken.None);

        Assert.True(updated.IsSuccess, updated.Error?.Message);
        Assert.Single(repository.Items);
        Assert.Equal(repository.Items[0].Id, updated.Value!.Id);
        Assert.Equal("1.5.0", repository.Items[0].MinVersion);
        Assert.Equal("1.8.0", repository.Items[0].LatestVersion);
        Assert.False(repository.Items[0].IsActive);
        Assert.Equal(2, unitOfWork.SaveCount);

        Assert.Equal(2, audit.Entries.Count);
        Assert.Equal("AppUpdatePolicy", audit.Entries[0].EntityType);
        Assert.Equal("UpsertAppUpdatePolicy", audit.Entries[0].Action);
        Assert.Null(audit.Entries[0].OldValues);
        Assert.Equal("İlk kural", audit.Entries[0].Reason);
        Assert.NotNull(audit.Entries[1].OldValues);
        Assert.Contains("MinVersion=1.0.0", audit.Entries[1].OldValues);
    }

    [Fact]
    public async Task AdminUpsert_ShouldFail_WhenRuleInvalid()
    {
        var repository = new FakeRepository<AppUpdatePolicy>();
        var unitOfWork = new FakeUnitOfWork();
        var sut = new UpsertAppUpdatePolicyCommandHandler(
            repository,
            unitOfWork,
            TestCurrentUserService.For(Guid.NewGuid(), "PlatformAdmin"),
            new TestAdminAuditSink(),
            new TestAdminAuditContext());

        var result = await sut.Handle(new UpsertAppUpdatePolicyCommand
        {
            Platform = "ios",
            MinVersion = "3.0.0",
            LatestVersion = "2.0.0",
            StoreUrl = AppStoreUrl,
            IsActive = true
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BUSINESS_RULE_VIOLATION", result.Error!.Code);
        Assert.Empty(repository.Items);
    }

    [Fact]
    public async Task AdminGetPolicies_ShouldReturnExistingRules()
    {
        var sut = new GetAdminAppUpdatePoliciesQueryHandler(
            new FakeRepository<AppUpdatePolicy>(new[] { AndroidPolicy(), new AppUpdatePolicy(
                "ios", "2.0.0", "2.1.0", AppStoreUrl, "Z", "O", true) }));

        var result = await sut.Handle(new GetAdminAppUpdatePoliciesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.Count);
        Assert.Contains(result.Value, p => p.Platform == "android" && p.StoreUrl == PlayStoreUrl);
        Assert.Contains(result.Value, p => p.Platform == "ios" && p.StoreUrl == AppStoreUrl);
    }

    [Fact]
    public void AdminPermissions_ShouldGrantAppUpdateToPlatformAdmin()
    {
        Assert.True(SystemAuthorization.HasPermission("PlatformAdmin", "app_update.read"));
        Assert.True(SystemAuthorization.HasPermission("PlatformAdmin", "app_update.manage"));
    }

    private static class SystemAuthorization
    {
        public static bool HasPermission(string role, string permission)
            => Rezervise.Application.Common.Authorization.AdminPermissions.HasPermission(role, permission);
    }
}
