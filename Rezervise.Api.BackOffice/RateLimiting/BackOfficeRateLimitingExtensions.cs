using System.Threading.RateLimiting;
using Rezervise.BackOffice.Api.Configuration;
using Microsoft.AspNetCore.RateLimiting;

namespace Rezervise.BackOffice.Api.RateLimiting
{
    /// <summary>
    /// Backoffice API'sinin uygulama düzeyindeki hız sınırlarını kaydeder.
    /// Politikalar burada tanımlanır; Program yalnızca uzantıyı çağırır ve
    /// <c>UseRateLimiter</c> ile boru hattına bağlar.
    /// </summary>
    public static class BackOfficeRateLimitingExtensions
    {
        /// <summary>Genel (tüm uçlar) politika adı.</summary>
        public const string GlobalPolicy = "BackOfficeGlobal";

        /// <summary>Giriş uçları için sıkı politika adı.</summary>
        public const string AuthPolicy = "BackOfficeAuth";

        /// <summary>
        /// Genel sınırı global limiter olarak, giriş sınırını adlandırılmış
        /// politika olarak kaydeder.
        /// </summary>
        /// <param name="services">Servis koleksiyonu.</param>
        /// <param name="configuration">Uygulama yapılandırması.</param>
        /// <returns>Aynı servis koleksiyonu.</returns>
        public static IServiceCollection AddBackOfficeRateLimiting(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configuration);

            var settings = configuration.GetSection(BackOfficeRateLimitingSettings.SectionName)
                .Get<BackOfficeRateLimitingSettings>() ?? new BackOfficeRateLimitingSettings();

            services.Configure<BackOfficeRateLimitingSettings>(
                configuration.GetSection(BackOfficeRateLimitingSettings.SectionName));

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    {
                        context.HttpContext.Response.Headers.RetryAfter =
                            ((int)retryAfter.TotalSeconds).ToString();
                    }

                    context.HttpContext.Response.ContentType = "application/problem+json";

                    await context.HttpContext.Response.WriteAsJsonAsync(new
                    {
                        type = "https://tools.ietf.org/html/rfc6585#section-4",
                        title = "Çok fazla istek gönderildi. Lütfen daha sonra tekrar deneyin.",
                        status = StatusCodes.Status429TooManyRequests,
                        correlationId = context.HttpContext.TraceIdentifier
                    }, cancellationToken);
                };

                // Uygulama düzeyinde genel sınır: hiçbir uç korumasız kalmaz.
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
                    httpContext =>
                    {
                        var partitionKey = ResolvePartitionKey(httpContext);

                        return RateLimitPartition.GetFixedWindowLimiter(
                            partitionKey: partitionKey,
                            factory: _ => new FixedWindowRateLimiterOptions
                            {
                                PermitLimit = settings.GlobalPermitLimit,
                                Window = TimeSpan.FromSeconds(settings.GlobalWindowSeconds),
                                QueueLimit = 0,
                                QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                            });
                    });

                // Giriş uçları için ayrı ve daha sıkı pencere. Endpoint bu politikayı
                // [EnableRateLimiting(AuthPolicy)] ile seçtiğinde global sınırın yerine geçer.
                options.AddPolicy(AuthPolicy, httpContext =>
                {
                    var partitionKey = ResolvePartitionKey(httpContext);

                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: partitionKey,
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = settings.AuthPermitLimit,
                            Window = TimeSpan.FromSeconds(settings.AuthWindowSeconds),
                            QueueLimit = 0,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                        });
                });
            });

            return services;
        }

        /// <summary>
        /// İstemciyi kimliğine göre böler: oturum açmış kullanıcı varsa kullanıcı,
        /// yoksa ters proxy'nin ilettiği gerçek istemci IP'si.
        /// </summary>
        private static string ResolvePartitionKey(HttpContext httpContext)
        {
            var userId = httpContext.User?.FindFirst("userId")?.Value;

            if (!string.IsNullOrWhiteSpace(userId))
                return $"user:{userId}";

            return $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
        }
    }
}
