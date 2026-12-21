using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Swashbuckle.AspNetCore.Swagger;

namespace Rezervise.Tests.Integration;

public class CapacityOpenApiTests
{
    [Theory]
    [InlineData("Rezervise.Api.Mobil", "/api/v2/pricing/rules", "/api/features")]
    [InlineData("Rezervise.Api.BackOffice", "/api/v1/owner/capacity/pricing/rules", "/api/v1/admin/features")]
    public async Task DocumentIncludesCapacityAndCatalog(string assembly, string path, string catalog)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = assembly, EnvironmentName = "Test" });
        builder.Services.AddControllers();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        await using var app = builder.Build();
        app.MapControllers();
        var swagger = app.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        Assert.Contains(path, swagger.Paths.Keys);
        Assert.Contains(catalog, swagger.Paths.Keys);
        Assert.Equal(2, swagger.Paths[path].Operations.Count);
        var root = path.Replace("pricing/rules","");
        foreach (var route in new[] { "walkin/{id}/book", "reports/margins", "recurring-series/{id}", "policy/blacklist", "messaging/test-send" })
            Assert.Contains(root+route,swagger.Paths.Keys);
        if (assembly == "Rezervise.Api.Mobil")
        {
            Assert.Contains("/api/v2/messaging/receipts", swagger.Paths.Keys);
            Assert.Contains("/api/app/update-check", swagger.Paths.Keys);
            var updateCheck = swagger.Paths["/api/app/update-check"].Operations.Values.Single();
            Assert.NotNull(updateCheck.Parameters);
            Assert.Contains(updateCheck.Parameters!, p => p.Name == "platform");
            Assert.Contains(updateCheck.Parameters!, p => p.Name == "version");
            Assert.Contains("200", updateCheck.Responses.Keys);
            Assert.Contains("400", updateCheck.Responses.Keys);
        }
        else
        {
            Assert.Contains("/api/v1/admin/app-update-policies", swagger.Paths.Keys);
        }
    }
}
