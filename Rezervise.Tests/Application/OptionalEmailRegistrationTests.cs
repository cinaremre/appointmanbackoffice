using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Features.Users.Commands.Login;
using Rezervise.Application.Features.Users.Commands.RegisterUser;
using Rezervise.Application.Features.Users.Commands.VerifyPhoneOtp;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.ValueObjects;
using Rezervise.Infrastructure.Services.Sms;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// E-posta opsiyoneldir (isletme sahibi ve musteri); dolu geldiginde format
/// ve benzersizlik kurallari uygulanir. E-postasiz kullanici OTP dogrulamasi
/// ile giris yapar ve giris yanitinda email null doner.
/// </summary>
public class OptionalEmailRegistrationTests
{
    private const string Password = "Passw0rd!23";
    private const string FixedOtp = "123456";
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(EnumUserRole.Customer)]
    [InlineData(EnumUserRole.BusinessOwner)]
    public async Task Register_ShouldSucceedWithoutEmail_ForSelfAssignableRole(EnumUserRole role)
    {
        var users = new FakeRepository<User>();
        var smsSender = new FakeSmsCodeSender();
        var emailQueue = new FakeEmailQueue();
        var handler = CreateRegisterHandler(users, smsSender, emailQueue);

        var command = NewCommand(role);
        command.Email = null;

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        var user = Assert.Single(users.Items);
        Assert.Null(user.Email);
        Assert.Null(user.EmailVerificationTokenHash);
        Assert.Empty(emailQueue.Sent);
        Assert.Equal(1, smsSender.SendCount);
        Assert.NotNull(user.PhoneVerificationCodeHash);
    }

    [Theory]
    [InlineData(EnumUserRole.Customer, "")]
    [InlineData(EnumUserRole.Customer, "   ")]
    [InlineData(EnumUserRole.BusinessOwner, null)]
    public void Validator_ShouldAllowEmptyEmail_ForAllRoles(EnumUserRole role, string? email)
    {
        var validator = new RegisterUserCommandValidator(new StubLocalizationService());
        var command = NewCommand(role);
        command.Email = email;

        var result = validator.Validate(command);

        Assert.True(result.IsValid, string.Join(", ", result.Errors.Select(e => e.ErrorMessage)));
    }

    [Theory]
    [InlineData(EnumUserRole.Customer)]
    [InlineData(EnumUserRole.BusinessOwner)]
    public void Validator_ShouldRejectInvalidNonEmptyEmail(EnumUserRole role)
    {
        var validator = new RegisterUserCommandValidator(new StubLocalizationService());
        var command = NewCommand(role);
        command.Email = "gecersiz-eposta";

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage == "Validation.EmailInvalid");
    }

    [Fact]
    public async Task Register_ShouldRejectDuplicateNonEmptyEmail()
    {
        var existing = TestData.NewUser(Guid.NewGuid(), EnumUserRole.Customer);
        var users = new FakeRepository<User>(new[] { existing });
        var handler = CreateRegisterHandler(users, new FakeSmsCodeSender(), new FakeEmailQueue());
        var command = NewCommand(EnumUserRole.BusinessOwner);
        command.Email = existing.Email;

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CONFLICT", result.Error!.Code);
        Assert.Equal("User.EmailTaken", result.Error.Message);
    }

    [Fact]
    public async Task Register_ShouldAllowMultipleUsersWithoutEmail()
    {
        var users = new FakeRepository<User>();
        var handler = CreateRegisterHandler(users, new FakeSmsCodeSender(), new FakeEmailQueue());

        var firstCommand = NewCommand(EnumUserRole.Customer);
        firstCommand.Email = null;
        var secondCommand = NewCommand(EnumUserRole.Customer);
        secondCommand.Email = "   ";
        secondCommand.PhoneNumber = "+905559998877";

        var first = await handler.Handle(firstCommand, CancellationToken.None);
        var second = await handler.Handle(secondCommand, CancellationToken.None);

        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(second.IsSuccess, second.Error?.Message);
        Assert.Equal(2, users.Items.Count);
        Assert.All(users.Items, u => Assert.Null(u.Email));
    }

    [Fact]
    public async Task EmailLessUser_ShouldVerifyPhoneAndLogin_WithNullEmailInResponse()
    {
        var users = new FakeRepository<User>();
        var unitOfWork = new FakeUnitOfWork();
        var otpOptions = NewOtpOptions();
        var otpService = new OtpCodeService(otpOptions);
        var smsSender = new FakeSmsCodeSender();
        var register = CreateRegisterHandler(users, smsSender, new FakeEmailQueue(),
            unitOfWork, otpService, otpOptions);
        var command = NewCommand(EnumUserRole.BusinessOwner);
        command.Email = string.Empty;

        var registered = await register.Handle(command, CancellationToken.None);
        Assert.True(registered.IsSuccess, registered.Error?.Message);

        var verify = new VerifyPhoneOtpCommandHandler(
            users, unitOfWork, otpService, new StubDateTimeService(Now));
        var verified = await verify.Handle(new VerifyPhoneOtpCommand
        {
            PhoneNumber = command.PhoneNumber,
            Code = FixedOtp
        }, CancellationToken.None);
        Assert.True(verified.IsSuccess, verified.Error?.Message);

        var login = new LoginCommandHandler(
            users, new FakeRepository<Business>(), unitOfWork, new FakeTokenService(),
            new RezerviseMetrics());
        var loggedIn = await login.Handle(new LoginCommand
        {
            Email = command.PhoneNumber,
            Password = Password
        }, CancellationToken.None);

        Assert.True(loggedIn.IsSuccess, loggedIn.Error?.Message);
        Assert.Null(loggedIn.Value!.Email);
        var user = Assert.Single(users.Items);
        Assert.True(user.IsPhoneVerified);
        Assert.False(user.IsEmailVerified);
    }

    private static RegisterUserCommand NewCommand(EnumUserRole role) => new()
    {
        FirstName = "Test",
        LastName = "Kullanici",
        Email = $"user-{Guid.NewGuid():N}@example.com",
        PhoneNumber = $"+90555{Random.Shared.Next(1000000, 9999999)}",
        Password = Password,
        Role = role
    };

    private static OtpOptions NewOtpOptions() => new()
    {
        FixedCode = FixedOtp,
        CodeLength = 6,
        LifetimeMinutes = 5,
        MaxAttempts = 5,
        ResendCooldownSeconds = 60
    };

    private static RegisterUserCommandHandler CreateRegisterHandler(
        FakeRepository<User> users,
        FakeSmsCodeSender smsSender,
        FakeEmailQueue emailQueue,
        FakeUnitOfWork? unitOfWork = null,
        IOtpCodeService? otpService = null,
        OtpOptions? otpOptions = null)
    {
        otpOptions ??= NewOtpOptions();
        return new RegisterUserCommandHandler(
            users,
            unitOfWork ?? new FakeUnitOfWork(),
            new RezerviseMetrics(),
            emailQueue,
            new EmailOptions { VerificationLinkBaseUrl = "http://localhost/api/Auth/verify-email" },
            new StubLocalizationService(),
            otpService ?? new OtpCodeService(otpOptions),
            smsSender,
            new StubDateTimeService(Now));
    }
}
