using Rezervise.Application.Features.Admin.Auth.Commands.AdminLogin;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.ValueObjects;
using Rezervise.Tests.Fakes;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Rezervise.Tests.Application;

/// <summary>
/// Backoffice girişi e-postasız işletme sahibi için telefonla da çalışmalıdır.
/// </summary>
public class AdminLoginPhoneTests
{
    private const string Phone = "+905557778899";
    private const string Password = "Passw0rd!23";

    [Fact]
    public async Task AdminLogin_ShouldSucceed_ForEmailLessOwner_WithPhone()
    {
        var user = NewOwnerWithoutEmail();
        var sut = new AdminLoginCommandHandler(
            new FakeRepository<User>(new[] { user }),
            new FakeTokenService(),
            new FakeUnitOfWork());

        var result = await sut.Handle(new AdminLoginCommand { Email = Phone, Password = Password }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(user.Id, result.Value!.UserId);
        Assert.Null(result.Value.Email);
        Assert.Equal("BusinessOwner", result.Value.Role);
    }

    [Fact]
    public async Task AdminLogin_ShouldReject_WrongPassword_ForPhoneLogin()
    {
        var user = NewOwnerWithoutEmail();
        var sut = new AdminLoginCommandHandler(
            new FakeRepository<User>(new[] { user }),
            new FakeTokenService(),
            new FakeUnitOfWork());

        var result = await sut.Handle(new AdminLoginCommand { Email = Phone, Password = "Wrong!Passw0rd" }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidCredentials", result.Error!.Message);
    }

    [Fact]
    public async Task AdminLogin_ShouldReturnSameError_ForInvalidPhoneFormat()
    {
        var sut = new AdminLoginCommandHandler(
            new FakeRepository<User>(),
            new FakeTokenService(),
            new FakeUnitOfWork());

        var result = await sut.Handle(new AdminLoginCommand { Email = "123", Password = Password }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidCredentials", result.Error!.Message);
    }

    private static User NewOwnerWithoutEmail()
    {
        var user = new User(
            Guid.NewGuid(),
            "Ayse",
            "Kaya",
            null,
            new PhoneNumber(Phone),
            EnumUserRole.BusinessOwner);

        user.SetPasswordHash(BCryptNet.HashPassword(Password));
        user.VerifyPhone();
        user.ClearDomainEvents();
        return user;
    }
}
