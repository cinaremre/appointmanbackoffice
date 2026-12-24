using Rezervise.Application;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Serialization;
using Rezervise.BackOffice.Api.Configuration;
using Rezervise.BackOffice.Api.Extensions;
using Rezervise.BackOffice.Api.Middleware;
using Rezervise.BackOffice.Api.RateLimiting;
using Rezervise.Infrastructure;
using Rezervise.Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using System.Net;
using System.Text;
using System.Security.Claims;
using Rezervise.Infrastructure.Extensions;

var builder = WebApplication.CreateBuilder(args);

// ===== Yapılandırma =====
var jwtSettings = builder.Configuration.GetSection(BackOfficeJwtSettings.SectionName)
    .Get<BackOfficeJwtSettings>() ?? new BackOfficeJwtSettings();

var paginationSettings = builder.Configuration.GetSection(PaginationSettings.SectionName)
    .Get<PaginationSettings>() ?? new PaginationSettings();

builder.Services.AddSingleton(paginationSettings);

// ===== Katmanlar =====
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

// MediatR tüm Application assembly'sını tarar: müşteri handler'larının
// bağımlılıkleri (e-posta kuyruğu, OTP, push, lokalizasyon) DI doğrulaması için
// burada da karşılanır; müşteri HTTP uçları backoffice'te açık DEGILDIR.
// Ortak altyapı tek uzantı ile kurulur (unutmaya karşı).
builder.Services.AddSharedInfrastructure(
    builder.Configuration,
    builder.Environment.IsDevelopment());
builder.Services.AddSingleton<Rezervise.Application.Common.Interfaces.ILocalizationService, BackOfficeLocalizationService>();

// ===== Yönetici kimliği: claim'lerden çözelir, gövdeye güvenilmez =====
builder.Services.AddBackOfficeCurrentUser();

// ===== Kimlik doğrulama: ayrı audience, müşteri token'lari geçersiz =====
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = jwtSettings.RequireHttpsMetadata;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
            ClockSkew = jwtSettings.ClockSkew,
            // TokenService rolleri ClaimTypes.Role olarak yazar; [Authorize(Roles=...)]
            // doğrulaması aynı claim türünü okumalıdır.
            RoleClaimType = ClaimTypes.Role
        };
    });

// ===== Permission bazlı yetki =====
builder.Services.AddBackOfficeAuthorization();

// ===== Denetim bağlamı =====
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAdminAuditContext, AdminAuditContextAccessor>();

// ===== MVC + ProblemDetails =====
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Tüm tarih alanları UTC "Z" ekiyle serileştirilir (mobil API ile aynı kural).
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
    });
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Model doğrulama hataları RFC 9457 ProblemDetails ile döner.
    options.InvalidModelStateResponseFactory = context =>
    {
        var problemDetails = new ProblemDetails
        {
            Type = "https://api.rezervise.com/problems/validation",
            Title = "İstek doğrulaması başarısız.",
            Status = StatusCodes.Status400BadRequest,
            Detail = "Gönderilen alanlar kurallara uygun değil.",
            Extensions =
            {
                ["traceId"] = context.HttpContext.Response.Headers["X-Correlation-ID"].ToString(),
                ["errors"] = context.ModelState
                    .Where(kv => kv.Value?.Errors.Count > 0)
                    .ToDictionary(kv => kv.Key, kv => kv.Value!.Errors.Select(e => e.ErrorMessage).ToArray())
            }
        };

        return new BadRequestObjectResult(problemDetails)
        {
            ContentTypes = { "application/problem+json" }
        };
    };
});

// Health endpoint: orkestrasyon ve izleme için (doküman 20.2). DB erişilemezse
// 503 döner ve istemciye sabit mesaj verilir.
builder.Services.AddHealthChecks()
    .AddCheck<Rezervise.Api.Shared.CapacityHealth>("capacity", tags: new[] { "capacity" })
    .AddDbContextCheck<AppDbContext>("database");

// ===== Rate limiting: backoffice ayrı pencere =====
// Genel sınır uygulama düzeyinde bağlanır; giriş uçları daha sıkı politikayı kullanır.
builder.Services.AddBackOfficeRateLimiting(builder.Configuration);

// ===== Ters proxy: gerçek istemci IP'si ve şeması =====
// Yalnızca yapılandırmada açıkça güvenilen ağlardan gelen X-Forwarded-* başlıkları
// kabul edilir. Üretimde nginx/Apache'in bulunduğu özel ağlar buraya yazılır.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;

    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();

    var networks = builder.Configuration
        .GetSection("ForwardedHeaders:KnownIPNetworks")
        .Get<string[]>() ?? [];

    foreach (var cidr in networks)
    {
        if (System.Net.IPNetwork.TryParse(cidr, out var network))
            options.KnownIPNetworks.Add(network);
    }
});

// ===== CORS: backoffice origin allowlist =====
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("BackOffice", policy =>
    {
        if (allowedOrigins.Length == 0)
            policy.SetIsOriginAllowed(_ => false);
        else
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();

        policy.AllowCredentials();
    });
});

// ===== OpenAPI: "Swagger:Enabled" ile açılıp kapanır (varsayılan: Development). =====
// Dokümantasyon salt okunurdur; API çağrıları X-Api-Key başlığı ister.
var swaggerEnabled = builder.Configuration.GetValue<bool?>("Swagger:Enabled")
                     ?? builder.Environment.IsDevelopment();

if (swaggerEnabled)
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(o =>
    {
        o.OperationFilter<Rezervise.Api.Shared.CapacityOperationFilter>();
        o.SchemaFilter<Rezervise.Api.Shared.EnumDocumentationSchemaFilter>();
        o.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo { Title = "Rezervise BackOffice API", Version = "v1" });

        o.AddSecurityDefinition("ApiKey", new Microsoft.OpenApi.OpenApiSecurityScheme
        {
            Description = "BackOffice veya web istemci anahtarı (X-Api-Key başlığı).",
            Name = "X-Api-Key",
            In = Microsoft.OpenApi.ParameterLocation.Header,
            Type = Microsoft.OpenApi.SecuritySchemeType.ApiKey
        });

        o.AddSecurityRequirement(document => new Microsoft.OpenApi.OpenApiSecurityRequirement
        {
            [new Microsoft.OpenApi.OpenApiSecuritySchemeReference("ApiKey", document)] = new List<string>()
        });
    });
}

builder.Services.AddHttpClient<Rezervise.Application.Features.Capacity.IMessageSender, Rezervise.Api.Shared.ChannelSender>(client =>
    client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddScoped<Rezervise.Application.Features.Capacity.Messaging>();
var app = builder.Build();

// ===== Pipeline =====
app.UseForwardedHeaders();

app.UseMiddleware<BackOfficeExceptionMiddleware>();

if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("BackOffice");

// Yalnızca kayıtlı BackOffice ve web istemcileri: geçerli X-Api-Key olmayan istek reddedilir.
app.UseMiddleware<ApiKeyMiddleware>();

app.UseAuthentication();

// Kimlik çözüldükten sonra çalışır: oturum açmış istemci kullanıcı bazında,
// anonim istemci gerçek IP bazında sınırlanır.
app.UseRateLimiter();

app.UseAuthorization();

// Health endpoint: orkestrasyon ve izleme için (doküman 20.2). DB erişilemezse
// 503 döner ve istemciye istemcinin doğrudan gösterebileceği mesaj taşınır.
app.MapHealthChecks("/health/capacity", new HealthCheckOptions
{
    Predicate = entry => entry.Tags.Contains("capacity")
}).RequireAuthorization();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = entry => !entry.Tags.Contains("capacity"),
    ResponseWriter = static async (context, report) =>
    {
        context.Response.ContentType = "application/json";

        if (report.Status == HealthStatus.Healthy)
        {
            await context.Response.WriteAsync("""{"status":"healthy"}""", context.RequestAborted);
            return;
        }

        await context.Response.WriteAsync(
            """{"statusCode":503,"code":"service_unavailable","message":"İşlem Şu Anda Gerçekleştirilemiyor. Lütfen Birazdan Tekrar Deneyin."}""",
            context.RequestAborted);
    }
})
.AllowAnonymous();

app.MapControllers();

// Veritabanını otomatik migrate et. Docker/Sunucu kurulumlarında tek
// hoşt kalkınca örnek veri de hazırlansın diye migrate sonrası seed
// çalıştırılır (müşteri API'si ile aynı desen: yan etkiler kapatılır).
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<Rezervise.Infrastructure.Persistence.Context.AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    await dbContext.Database.MigrateAsync();

    // Seed sırasında üretilen domain event'leri e-posta/audit yan etkisi üretmez.
    var sideEffects = scope.ServiceProvider.GetRequiredService<Rezervise.Application.Common.Services.EventSideEffectDeduplicator>();
    var sideEffectsWereEnabled = sideEffects.Enabled;
    sideEffects.Enabled = false;

    try
    {
        await Rezervise.Infrastructure.Persistence.SeedData.SeedOrchestrator.SeedAllAsync(
            dbContext, logger, app.Environment.EnvironmentName);

        await Rezervise.Infrastructure.Persistence.SeedData.InitialAdminBootstrapper.EnsureCreatedAsync(
            dbContext, builder.Configuration, logger, app.Environment.EnvironmentName);
    }
    finally
    {
        sideEffects.Enabled = sideEffectsWereEnabled;
    }
}

app.Run();
