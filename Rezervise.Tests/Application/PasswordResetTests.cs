using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Security;
using Rezervise.Application.Features.Users.Commands.ForgotPassword;
using Rezervise.Application.Features.Users.Commands.ResetPassword;
using Rezervise.Domain.Entities;
using Rezervise.Domain.ValueObjects;
using Rezervise.Infrastructure.Services.Sms;
using Rezervise.Tests.Fakes;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Rezervise.Tests.Application;

/// <summary>
/// SMS tabanli sifre sifirlama: kod uretimi/dogrulamasi, tek kullanim,
/// amac ayrimi, siralama/limit ve atomik parola guncelleme kurallari.
/// </summary>
public class PasswordResetTests
{
    private const string Phone = "+905551112233";
    private const string FixedCode = "123456";
    private const string OldPassword = "OldPassw0rd!23";
    private const string NewPassword = "NewPassw0rd!45";
    private static readonly DateTime Now = new(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ForgotPassword_ShouldIssueCodeAndSendSms_ForRegisteredUser()
    {
        var user = NewUser();
        var smsSender = new FakeSmsCodeSender();
        var sut = CreateForgotHandler(user, smsSender, new StubDateTimeService(Now), new PasswordResetRequestLimiter());

        var result = await sut.Handle(new ForgotPasswordCommand { PhoneNumber = Phone }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(1, smsSender.SendCount);
        Assert.Equal(Phone, smsSender.Sent[0].PhoneNumber);
        Assert.Equal(FixedCode, smsSender.Sent[0].Code);
        Assert.NotNull(user.PasswordResetCodeHash);
        Assert.NotEqual(FixedCode, user.PasswordResetCodeHash);
        Assert.Equal(Now.AddMinutes(5), user.PasswordResetCodeExpiresAt);
    }

    [Fact]
    public async Task ForgotPassword_ShouldReturnSuccessWithoutSms_ForUnknownPhone()
    {
        var smsSender = new FakeSmsCodeSender();
        var sut = new ForgotPasswordCommandHandler(
            new FakeRepository<User>(),
            new FakeUnitOfWork(),
            new PasswordResetCodeService(NewOptions()),
            new PasswordResetRequestLimiter(),
            smsSender,
            new StubDateTimeService(Now),
            NewOptions());

        var result = await sut.Handle(new ForgotPasswordCommand { PhoneNumber = Phone }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, smsSender.SendCount);
    }

    [Fact]
    public async Task ForgotPassword_ShouldReturnValidationError_ForInvalidPhone()
    {
        var sut = CreateForgotHandler(NewUser(), new FakeSmsCodeSender(),
            new StubDateTimeService(Now), new PasswordResetRequestLimiter());

        var result = await sut.Handle(new ForgotPasswordCommand { PhoneNumber = "not-a-phone" }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PasswordReset.InvalidPhoneNumber", result.Error!.Message);
    }

    [Fact]
    public async Task ForgotPassword_ShouldRateLimitRepeatedRequests_EvenForUnknownPhone()
    {
        var clock = new StubDateTimeService(Now);
        var limiter = new PasswordResetRequestLimiter();
        var smsSender = new FakeSmsCodeSender();
        var sut = CreateForgotHandler(NewUser(), smsSender, clock, limiter);

        var first = await sut.Handle(new ForgotPasswordCommand { PhoneNumber = Phone }, CancellationToken.None);
        var second = await sut.Handle(new ForgotPasswordCommand { PhoneNumber = Phone }, CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsFailure);
        Assert.Equal("TOO_MANY_REQUESTS", second.Error!.Code);
        Assert.Equal("PasswordReset.SmsRateLimited", second.Error.Key);
        Assert.True(second.Error.RetryAfterSeconds > 0);
        Assert.Equal(1, smsSender.SendCount);

        clock.UtcNow = Now.AddSeconds(181);
        var third = await sut.Handle(new ForgotPasswordCommand { PhoneNumber = Phone }, CancellationToken.None);
        Assert.True(third.IsSuccess, third.Error?.Message);
    }

    [Fact]
    public async Task ResetPassword_ShouldUpdatePasswordConsumeCodeAndRevokeRefreshToken()
    {
        var user = NewUser();
        IssueRefreshToken(user);
        var code = IssueResetCode(user);
        var unitOfWork = new FakeUnitOfWork();
        var sut = CreateResetHandler(user, unitOfWork, new StubDateTimeService(Now));

        var result = await sut.Handle(new ResetPasswordCommand
        {
            PhoneNumber = Phone,
            Code = code,
            NewPassword = NewPassword
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.False(BCryptNet.Verify(OldPassword, user.PasswordHash));
        Assert.True(BCryptNet.Verify(NewPassword, user.PasswordHash));
        Assert.NotNull(user.PasswordResetCodeConsumedAt);
        Assert.Null(user.PasswordResetCodeExpiresAt);
        Assert.Null(user.RefreshTokenHash);
        Assert.NotNull(user.RefreshTokenRevokedAtUtc);
        Assert.Equal(System.Data.IsolationLevel.Serializable, unitOfWork.LastIsolationLevel);
    }

    [Fact]
    public async Task ResetPassword_ShouldRejectWrongCode_AndIncrementAttempts()
    {
        var user = NewUser();
        var correct = IssueResetCode(user);
        var sut = CreateResetHandler(user, new FakeUnitOfWork(), new StubDateTimeService(Now));

        var result = await sut.Handle(new ResetPasswordCommand
        {
            PhoneNumber = Phone,
            Code = correct == "000000" ? "111111" : "000000",
            NewPassword = NewPassword
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PasswordReset.InvalidCode", result.Error!.Message);
        Assert.Equal(1, user.PasswordResetAttemptCount);
        Assert.True(BCryptNet.Verify(OldPassword, user.PasswordHash));
    }

    [Fact]
    public async Task ResetPassword_ShouldRejectExpiredCode()
    {
        var user = NewUser();
        var code = IssueResetCode(user);
        var sut = CreateResetHandler(user, new FakeUnitOfWork(),
            new StubDateTimeService(Now.AddMinutes(6)));

        var result = await sut.Handle(new ResetPasswordCommand
        {
            PhoneNumber = Phone,
            Code = code,
            NewPassword = NewPassword
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PasswordReset.CodeExpired", result.Error!.Message);
    }

    [Fact]
    public async Task ResetPassword_ShouldRejectReuseOfConsumedCode()
    {
        var user = NewUser();
        var code = IssueResetCode(user);
        var sut = CreateResetHandler(user, new FakeUnitOfWork(), new StubDateTimeService(Now));
        var command = new ResetPasswordCommand
        {
            PhoneNumber = Phone,
            Code = code,
            NewPassword = NewPassword
        };

        var first = await sut.Handle(command, CancellationToken.None);
        var second = await sut.Handle(command, CancellationToken.None);

        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(second.IsFailure);
        Assert.Equal("PasswordReset.CodeAlreadyUsed", second.Error!.Message);
    }

    [Fact]
    public async Task ResetPassword_ShouldRejectAfterMaxAttempts()
    {
        var options = NewOptions();
        options.MaxAttempts = 2;
        var user = NewUser();
        var code = IssueResetCode(user);
        var sut = CreateResetHandler(user, new FakeUnitOfWork(), new StubDateTimeService(Now), options);
        var wrongCode = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < options.MaxAttempts; i++)
        {
            var failed = await sut.Handle(new ResetPasswordCommand
            {
                PhoneNumber = Phone,
                Code = wrongCode,
                NewPassword = NewPassword
            }, CancellationToken.None);
            Assert.Equal("PasswordReset.InvalidCode", failed.Error!.Message);
        }

        var blocked = await sut.Handle(new ResetPasswordCommand
        {
            PhoneNumber = Phone,
            Code = code,
            NewPassword = NewPassword
        }, CancellationToken.None);

        Assert.True(blocked.IsFailure);
        Assert.Equal("PasswordReset.TooManyAttempts", blocked.Error!.Message);
    }

    [Fact]
    public async Task ResetPassword_ShouldNotAcceptPhoneVerificationOtpCode()
    {
        var user = NewUser();
        var otp = new PasswordResetCodeService(NewOptions());
        otp.IssueCode(user, Now); // Once sifirlama kodu uretilir.
        // Telefon dogrulama kodu farkli alanda tutulur; sifirlama kodu
        // alanlari temizlendiginde dogrulama kodu sifirlama icin kullanilamaz.
        user.ClearPasswordResetCode();
        user.IssuePhoneVerificationCode(RefreshTokenHasher.Hash(FixedCode), Now.AddMinutes(5), Now);
        var sut = CreateResetHandler(user, new FakeUnitOfWork(), new StubDateTimeService(Now));

        var result = await sut.Handle(new ResetPasswordCommand
        {
            PhoneNumber = Phone,
            Code = FixedCode,
            NewPassword = NewPassword
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PasswordReset.InvalidCode", result.Error!.Message);
    }

    [Fact]
    public async Task ResetPassword_ShouldRejectUnknownPhone()
    {
        var sut = new ResetPasswordCommandHandler(
            new FakeRepository<User>(),
            new FakeUnitOfWork(),
            new PasswordResetCodeService(NewOptions()),
            new StubDateTimeService(Now));

        var result = await sut.Handle(new ResetPasswordCommand
        {
            PhoneNumber = Phone,
            Code = FixedCode,
            NewPassword = NewPassword
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PasswordReset.InvalidCode", result.Error!.Message);
    }

    [Fact]
    public async Task ResetPassword_ShouldRejectWeakPassword()
    {
        var user = NewUser();
        var code = IssueResetCode(user);
        var sut = CreateResetHandler(user, new FakeUnitOfWork(), new StubDateTimeService(Now));

        var result = await sut.Handle(new ResetPasswordCommand
        {
            PhoneNumber = Phone,
            Code = code,
            NewPassword = "weak"
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PasswordReset.WeakPassword", result.Error!.Message);
        Assert.True(BCryptNet.Verify(OldPassword, user.PasswordHash));
    }

    [Fact]
    public async Task ForgotPassword_ShouldInvalidatePreviousCode_WhenNewCodeIssuedAfterCooldown()
    {
        var user = NewUser();
        var options = NewOptions();
        options.FixedCode = "111111";
        var clock = new StubDateTimeService(Now);
        var limiter = new PasswordResetRequestLimiter();
        var sut = new ForgotPasswordCommandHandler(
            new FakeRepository<User>(new[] { user }),
            new FakeUnitOfWork(),
            new PasswordResetCodeService(options),
            limiter,
            new FakeSmsCodeSender(),
            clock,
            options);

        await sut.Handle(new ForgotPasswordCommand { PhoneNumber = Phone }, CancellationToken.None);
        clock.UtcNow = Now.AddSeconds(181);
        options.FixedCode = "222222";
        await sut.Handle(new ForgotPasswordCommand { PhoneNumber = Phone }, CancellationToken.None);

        var reset = CreateResetHandler(user, new FakeUnitOfWork(), new StubDateTimeService(clock.UtcNow), options);
        var oldCodeResult = await reset.Handle(new ResetPasswordCommand
        {
            PhoneNumber = Phone,
            Code = "111111",
            NewPassword = NewPassword
        }, CancellationToken.None);

        Assert.True(oldCodeResult.IsFailure);
        Assert.Equal("PasswordReset.InvalidCode", oldCodeResult.Error!.Message);
    }

    private static User NewUser()
    {
        var user = new User(
            Guid.NewGuid(), "Test", "Kullanici",
            new Email($"reset-{Guid.NewGuid():N}@test.com"),
            new PhoneNumber(Phone),
            Rezervise.Domain.Enums.EnumUserRole.Customer);
        user.SetPasswordHash(BCryptNet.HashPassword(OldPassword));
        user.ClearDomainEvents();
        return user;
    }

    private static void IssueRefreshToken(User user)
    {
        user.IssueRefreshToken("refresh-token-hash", Now.AddDays(7), Now);
    }

    private static string IssueResetCode(User user)
    {
        var service = new PasswordResetCodeService(NewOptions());
        return service.IssueCode(user, Now);
    }

    private static OtpOptions NewOptions() => new()
    {
        FixedCode = FixedCode,
        CodeLength = 6,
        LifetimeMinutes = 5,
        MaxAttempts = 5,
        ResendCooldownSeconds = 180
    };

    private static ForgotPasswordCommandHandler CreateForgotHandler(
        User user,
        FakeSmsCodeSender smsSender,
        StubDateTimeService clock,
        PasswordResetRequestLimiter limiter)
    {
        var options = NewOptions();
        return new ForgotPasswordCommandHandler(
            new FakeRepository<User>(new[] { user }),
            new FakeUnitOfWork(),
            new PasswordResetCodeService(options),
            limiter,
            smsSender,
            clock,
            options);
    }

    private static ResetPasswordCommandHandler CreateResetHandler(
        User user,
        FakeUnitOfWork unitOfWork,
        StubDateTimeService clock,
        OtpOptions? options = null)
        => new(
            new FakeRepository<User>(new[] { user }),
            unitOfWork,
            new PasswordResetCodeService(options ?? NewOptions()),
            clock);
}
