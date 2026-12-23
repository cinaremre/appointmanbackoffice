using Microsoft.Extensions.Configuration;
using System.IdentityModel.Tokens.Jwt;
using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Common.Services;
using Rezervise.Application.Features.Admin.Auth.Commands.AdminLogin;
using Rezervise.Application.Features.Users.Commands.Login;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.ValueObjects;
using Rezervise.Tests.Fakes;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Rezervise.Tests.Application;

/// <summary>
/// E-postasız kullanıcı için gerçek token üretimi: Email claim'i null olamaz;
/// mobil ve backoffice girişleri token üretirken hata vermemelidir.
/// </summary>
public class EmailLessTokenTests
{
    private const string Phone = "+905551230000";
    private const string Password = "Passw0rd!23";

    [Fact]
    public async Task MobileLogin_ShouldIssueToken_ForEmailLessUserWithVerifiedPhone()
    {
        var user = NewUser(EnumUserRole.Customer);
        var sut = new LoginCommandHandler(
            new FakeRepository<User>(new[] { user }),
            new FakeRepository<Business>(),
            new FakeUnitOfWork(),
            NewTokenService(),
            new RezerviseMetrics());

        var result = await sut.Handle(new LoginCommand { Email = Phone, Password = Password }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.False(string.IsNullOrWhiteSpace(result.Value!.AccessToken));
        Assert.Null(result.Value.Email);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Value.AccessToken);
        Assert.DoesNotContain(jwt.Claims, c => c.Type == JwtRegisteredClaimNames.Email);
        Assert.Contains(jwt.Claims, c => c.Type == "userId" && c.Value == user.Id.ToString());
    }

    [Fact]
    public async Task BackOfficeLogin_ShouldIssueToken_ForEmailLessOwnerWithPhone()
    {
        var user = NewUser(EnumUserRole.BusinessOwner);
        var sut = new AdminLoginCommandHandler(
            new FakeRepository<User>(new[] { user }),
            NewTokenService(),
            new FakeUnitOfWork());

        var result = await sut.Handle(new AdminLoginCommand { Email = Phone, Password = Password }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.False(string.IsNullOrWhiteSpace(result.Value!.AccessToken));
    }

    private static User NewUser(EnumUserRole role)
    {
        var user = new User(Guid.NewGuid(), "Test", "Kullanici", null, new PhoneNumber(Phone), role);
        user.SetPasswordHash(BCryptNet.HashPassword(Password));
        user.VerifyPhone();
        user.ClearDomainEvents();
        return user;
    }

    private static TokenService NewTokenService()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["JwtSettings:Secret"] = "unit-test-secret-key-that-is-long-enough-for-hmac-sha256-signing-1234567890",
                ["JwtSettings:Issuer"] = "https://Rezervise.local",
                ["JwtSettings:Audience"] = "Rezervise-Users",
                ["JwtSettings:ExpirationInMinutes"] = "60"
            })
            .Build();

        return new TokenService(configuration);
    }
}
