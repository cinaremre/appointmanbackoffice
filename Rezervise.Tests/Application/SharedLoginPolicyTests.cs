using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Features.Admin.Auth.Commands.AdminLogin;
using Rezervise.Application.Features.Users.Commands.Login;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.ValueObjects;
using Rezervise.Tests.Fakes;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Rezervise.Tests.Application;

/// <summary>
/// Mobil ve backoffice girişlerinin aynı hesap durumu politikasını uyguladığını
/// doğrular: pasif (Inactive), idari kilitli (Locked) ve süreli kilitli işletme
/// sahibine iki host da token vermemelidir.
/// </summary>
public class SharedLoginPolicyTests
{
    private const string Password = "Passw0rd!23";

    public enum BlockedState
    {
        Inactive,
        AdminLocked,
        TemporaryLocked
    }

    [Theory]
    [InlineData(BlockedState.Inactive, "Auth.AccountDisabled")]
    [InlineData(BlockedState.AdminLocked, "Auth.AccountLocked")]
    [InlineData(BlockedState.TemporaryLocked, "Auth.AccountLocked")]
    public async Task MobileLogin_ShouldNotIssueToken_ForBlockedBusinessOwner(
        BlockedState state,
        string expectedError)
    {
        var user = NewOwner(state);
        var tokenService = new FakeTokenService();
        var sut = new LoginCommandHandler(
            new FakeRepository<User>(new[] { user }),
            new FakeRepository<Business>(),
            new FakeUnitOfWork(),
            tokenService,
            new RezerviseMetrics());

        var result = await sut.Handle(
            new LoginCommand { Email = user.Email, Password = Password },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedError, result.Error!.Message);
        Assert.Equal(0, tokenService.GenerateAccessTokenCalls);
    }

    [Theory]
    [InlineData(BlockedState.Inactive, "Auth.AccountDisabled")]
    [InlineData(BlockedState.AdminLocked, "Auth.AccountLocked")]
    [InlineData(BlockedState.TemporaryLocked, "Auth.AccountLocked")]
    public async Task BackOfficeLogin_ShouldNotIssueToken_ForBlockedBusinessOwner(
        BlockedState state,
        string expectedError)
    {
        var user = NewOwner(state);
        var tokenService = new FakeTokenService();
        var sut = new AdminLoginCommandHandler(
            new FakeRepository<User>(new[] { user }),
            tokenService,
            new FakeUnitOfWork());

        var result = await sut.Handle(
            new AdminLoginCommand { Email = user.Email, Password = Password },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedError, result.Error!.Message);
        Assert.Equal(0, tokenService.GenerateAccessTokenCalls);
    }

    [Fact]
    public async Task BackOfficeLogin_ShouldRecordFailedAttempt_ForWrongPassword()
    {
        var user = NewOwner(null);
        var unitOfWork = new FakeUnitOfWork();
        var sut = new AdminLoginCommandHandler(
            new FakeRepository<User>(new[] { user }),
            new FakeTokenService(),
            unitOfWork);

        var result = await sut.Handle(
            new AdminLoginCommand { Email = user.Email, Password = "WrongPassword!1" },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(1, user.AccessFailedCount);
        Assert.True(unitOfWork.SaveCount > 0);
    }

    private static User NewOwner(BlockedState? state)
    {
        var user = new User(
            Guid.NewGuid(),
            "Test",
            "Sahip",
            new Email($"owner-{Guid.NewGuid():N}@test.com"),
            new PhoneNumber($"+9055{Random.Shared.Next(10_000_000, 99_999_999)}"),
            EnumUserRole.BusinessOwner);

        user.SetPasswordHash(BCryptNet.HashPassword(Password));
        user.VerifyEmail();
        user.VerifyPhone();
        user.ClearDomainEvents();

        switch (state)
        {
            case BlockedState.Inactive:
                user.DeactivateAccount("test");
                break;

            case BlockedState.AdminLocked:
                user.LockAccount("test", "test");
                break;

            case BlockedState.TemporaryLocked:
                for (var attempt = 0; attempt < 5; attempt++)
                    user.RegisterFailedLogin(5, TimeSpan.FromMinutes(15));
                break;
        }

        return user;
    }
}
