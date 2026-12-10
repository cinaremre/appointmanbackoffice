using System.Net;
using Rezervise.BackOffice.Api.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Rezervise.Tests.Api;

/// <summary>
/// Backoffice hız sınırlarının gerçek boru hattında (ters proxy başlığıyla)
/// uygulandığını doğrular. Test, Apache/nginx yerleşimini temsil etmek için
/// güvenilen loopback proxy'den gelen X-Forwarded-For başlığını kullanır.
/// </summary>
public class BackOfficeRateLimitingTests
{
    [Fact]
    public async Task LoginPolicy_ShouldReturn429_AfterThreshold_ForSameProxiedClient()
    {
        await using var app = await StartAsync(authLimit: 2, globalLimit: 100);

        using var firstClient = CreateClient(app, "203.0.113.10");
        Assert.Equal(HttpStatusCode.OK, await PostLoginAsync(firstClient));
        Assert.Equal(HttpStatusCode.OK, await PostLoginAsync(firstClient));

        var rejected = await firstClient.PostAsync("/api/v1/admin/auth/login", content: null);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.Contains("Retry-After"));

        // Aynı proxy'den gelen farklı istemci kendi bütçesine sahiptir.
        using var secondClient = CreateClient(app, "203.0.113.11");
        Assert.Equal(HttpStatusCode.OK, await PostLoginAsync(secondClient));
    }

    [Fact]
    public async Task GlobalPolicy_ShouldApplyToEndpointsWithoutOwnPolicy()
    {
        await using var app = await StartAsync(authLimit: 100, globalLimit: 2);

        using var client = CreateClient(app, "203.0.113.20");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/ping")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/ping")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/ping")).StatusCode);
    }

    private static async Task<HttpStatusCode> PostLoginAsync(HttpClient client)
        => (await client.PostAsync("/api/v1/admin/auth/login", content: null)).StatusCode;

    private static HttpClient CreateClient(WebApplication app, string forwardedFor)
    {
        var client = new HttpClient
        {
            BaseAddress = new Uri(app.Urls.Single())
        };

        client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
        return client;
    }

    private static async Task<WebApplication> StartAsync(int authLimit, int globalLimit)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RateLimiting:GlobalPermitLimit"] = globalLimit.ToString(),
            ["RateLimiting:GlobalWindowSeconds"] = "60",
            ["RateLimiting:AuthPermitLimit"] = authLimit.ToString(),
            ["RateLimiting:AuthWindowSeconds"] = "60"
        });

        builder.Services.AddBackOfficeRateLimiting(builder.Configuration);

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("127.0.0.1/32"));
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("::1/128"));
        });

        var app = builder.Build();

        app.UseForwardedHeaders();
        app.UseRateLimiter();

        app.MapPost("/api/v1/admin/auth/login", () => "ok")
            .RequireRateLimiting(BackOfficeRateLimitingExtensions.AuthPolicy);

        app.MapGet("/api/ping", () => "ok");

        await app.StartAsync();
        return app;
    }
}
