using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Rezervise.Infrastructure.Persistence.Context;
using Rezervise.Domain.Entities;
using Rezervise.Application.Features.Capacity;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.OpenApi;

namespace Rezervise.Api.Shared;

public sealed class CapacityHealth(IServiceScopeFactory scopes, IConfiguration config) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<IMessageSender>();
        var late = DateTime.UtcNow.AddMinutes(-20);
        if (await db.Set<MessageLog>().AnyAsync(x => !x.IsDeleted &&
            ((x.DueAt < late && (x.Status == "Retry" || x.Status == "Queued" || x.Status == "Sending")) ||
            x.CreatedAt < late && x.Status == "Event"), ct))
            return HealthCheckResult.Degraded("Mesaj kuyruğu gecikiyor.");
        if (config.GetValue<bool>("Messaging:Enabled") &&
            (!sender.Enabled("Sms") && await db.Set<Business>().AnyAsync(x => x.SmsEnabled && !x.IsDeleted, ct) ||
             !sender.Enabled("WhatsApp") && await db.Set<Business>().AnyAsync(x => x.WhatsAppEnabled && !x.IsDeleted, ct)))
            return HealthCheckResult.Degraded("Etkin kanal için sağlayıcı tanımı eksik.");
        return HealthCheckResult.Healthy();
    }
}

public sealed class CapacityOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var path = context.ApiDescription.RelativePath?.ToLowerInvariant() ?? "";
        if (context.MethodInfo.DeclaringType != typeof(CapacityController) && !path.Contains("addons") && !path.Contains("features")) return;
        var gate = path switch
        {
            var p when p.Contains("reports/") => "ADVANCED_REPORTING",
            var p when p.Contains("pricing/rules") => "DYNAMIC_PRICING",
            var p when p.Contains("resources") => "RESOURCE_CAPACITY",
            var p when p.Contains("recurring-series") => "RECURRING_APPOINTMENTS",
            var p when p.Contains("walkin/") => "WALKIN_QUEUE",
            var p when p.Contains("messaging/") => "SMS_REMINDER / WHATSAPP_REMINDER (kanal bazında)",
            var p when p.Contains("waitlist/settings") => "WAITLIST_AUTOMATION (otomatik teklif açılırken)",
            _ => "İşletme yetkileri işleme göre kontrol edilir."
        };
        var sample = path.EndsWith("waitlist/settings") ? """{"autoOffer":true,"maxCandidates":5,"offerTtlMinutes":10,"priorityRule":"FIFO"}""" :
            path.EndsWith("messaging/test-send") ? """{"channel":"Sms"}""" :
            path.EndsWith("addons") ? """{"featureCode":"SMS_REMINDER","quantity":1,"billingPeriod":0}""" : "";
        operation.Description = $"{gate}\n\n403 FEATURE_NOT_ENABLED / FORBIDDEN · 409 FEATURE_QUOTA_EXCEEDED / CONFLICT.\n\n" +
            (sample.Length > 0 ? "Örnek JSON\n\n    " + sample + "\n\n" : "") +
            """Örnek hata {"status":403,"code":"FEATURE_NOT_ENABLED"}""";
    }
}
