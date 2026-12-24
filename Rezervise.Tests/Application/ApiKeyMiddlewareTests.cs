using Microsoft.AspNetCore.Http;
using Rezervise.Application.Common.Security;
using Rezervise.BackOffice.Api.Middleware;
using Rezervise.Domain.Entities;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// BackOffice API anahtar doğrulaması: yalnızca kayıtlı ve aktif istemci
/// anahtarları kabul edilir; Swagger ve CORS ön uçuşu muaftır.
/// </summary>
public class ApiKeyMiddlewareTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);
    private const string BackOfficeKey = "rzv_bo_test_backoffice_key_0123456789abcdefghijklmnop";

    [Fact]
    public async Task Request_WithoutHeader_IsRejected_AndDoesNotReachEndpoint()
    {
        var (status, reached) = await InvokeAsync(path: "/api/v1/admin/auth/login", headerValue: null);

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.False(reached);
    }

    [Fact]
    public async Task Request_WithUnknownKey_IsRejected()
    {
        var (status, reached) = await InvokeAsync("/api/v1/admin/users", "rzv_bo_wrong_key");

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.False(reached);
    }

    [Fact]
    public async Task Request_WithInactiveKey_IsRejected()
    {
        var client = NewClient("backoffice", BackOfficeKey);
        client.Deactivate();

        var (status, reached) = await InvokeAsync("/api/v1/admin/users", BackOfficeKey, client);

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.False(reached);
    }

    [Fact]
    public async Task Request_WithValidKey_ReachesEndpoint_AndRecordsClientName()
    {
        var client = NewClient("backoffice", BackOfficeKey);
        var unitOfWork = new FakeUnitOfWork();

        var (status, reached, clientName) = await InvokeWithContextAsync(
            "/api/v1/admin/users", BackOfficeKey, client, unitOfWork);

        Assert.True(reached);
        Assert.Equal("backoffice", clientName);
        Assert.Equal(1, unitOfWork.SaveCount);
        Assert.Equal(Now, client.LastUsedAtUtc);
        Assert.NotEqual(StatusCodes.Status401Unauthorized, status);
    }

    [Fact]
    public async Task LastUsed_IsNotRewritten_WithinFiveMinutes()
    {
        var client = NewClient("web", BackOfficeKey);
        client.Touch(Now.AddMinutes(-1));
        var unitOfWork = new FakeUnitOfWork();

        await InvokeWithContextAsync("/api/v1/admin/users", BackOfficeKey, client, unitOfWork);

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Theory]
    [InlineData("/swagger/index.html")]
    [InlineData("/swagger/v1/swagger.json")]
    public async Task Swagger_IsExempt_FromApiKey(string path)
    {
        var (status, reached) = await InvokeAsync(path, headerValue: null);

        Assert.True(reached);
        Assert.NotEqual(StatusCodes.Status401Unauthorized, status);
    }

    [Fact]
    public async Task CorsPreflight_IsExempt_FromApiKey()
    {
        var (_, reached) = await InvokeAsync("/api/v1/admin/users", headerValue: null, method: HttpMethods.Options);

        Assert.True(reached);
    }

    [Fact]
    public void ApiKeyHasher_ShouldProduceStableLowercaseSha256_AndRandomKeys()
    {
        var hash = ApiKeyHasher.Hash(BackOfficeKey);

        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, hash.ToLowerInvariant());
        Assert.Equal(hash, ApiKeyHasher.Hash("  " + BackOfficeKey + "  "));

        var first = ApiKeyHasher.Generate("rzv_web_");
        var second = ApiKeyHasher.Generate("rzv_web_");

        Assert.StartsWith("rzv_web_", first);
        Assert.True(first.Length >= 40);
        Assert.NotEqual(first, second);
    }

    private static ApiClient NewClient(string name, string key)
        => new(name, ApiKeyHasher.Hash(key), Now.AddDays(-1));

    private static async Task<(int Status, bool Reached)> InvokeAsync(
        string path,
        string? headerValue,
        ApiClient? client = null,
        string method = "GET")
    {
        var result = await InvokeWithContextAsync(path, headerValue, client, new FakeUnitOfWork(), method);
        return (result.Status, result.Reached);
    }

    private static async Task<(int Status, bool Reached, string? ClientName)> InvokeWithContextAsync(
        string path,
        string? headerValue,
        ApiClient? client,
        FakeUnitOfWork unitOfWork,
        string method = "GET")
    {
        var repository = new FakeRepository<ApiClient>(client is null ? Array.Empty<ApiClient>() : new[] { client });

        var reached = false;
        var middleware = new ApiKeyMiddleware(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        });

        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        if (headerValue is not null)
            context.Request.Headers[ApiKeyMiddleware.HeaderName] = headerValue;

        await middleware.InvokeAsync(
            context,
            repository,
            unitOfWork,
            new StubDateTimeService(Now));

        var clientName = context.Items.TryGetValue(ApiKeyMiddleware.ClientItemKey, out var name) ? name as string : null;

        return (context.Response.StatusCode, reached, clientName);
    }
}
