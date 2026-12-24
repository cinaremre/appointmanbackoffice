using Rezervise.Application.Common.Security;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using Microsoft.AspNetCore.Http;

namespace Rezervise.BackOffice.Api.Middleware
{
    /// <summary>
    /// Her istekte <c>X-Api-Key</c> başlığını doğrular. Anahtar özeti
    /// <c>ApiClients</c> tablosundaki aktif bir istemciyle eşleşmezse istek
    /// 401 ile reddedilir; yalnızca BackOffice ve web istemcilerinin anahtarları
    /// kabul edilir.
    /// Muaf tutulanlar: Swagger dokümantasyonu (salt okunur) ve CORS ön uçuşu (OPTIONS).
    /// </summary>
    public sealed class ApiKeyMiddleware
    {
        public const string HeaderName = "X-Api-Key";

        /// <summary>İstemci adını (ör. "backoffice") taşıyan HttpContext anahtarı.</summary>
        public const string ClientItemKey = "ApiClientName";

        private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(5);

        private readonly RequestDelegate _next;

        public ApiKeyMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(
            HttpContext context,
            IRepository<ApiClient> clients,
            IUnitOfWork unitOfWork,
            IDateTimeService clock)
        {
            if (HttpMethods.IsOptions(context.Request.Method) || IsExempt(context.Request.Path))
            {
                await _next(context);
                return;
            }

            if (!context.Request.Headers.TryGetValue(HeaderName, out var headerValues))
            {
                await RejectAsync(context);
                return;
            }

            var apiKey = headerValues.ToString().Trim();

            if (apiKey.Length == 0)
            {
                await RejectAsync(context);
                return;
            }

            var hash = ApiKeyHasher.Hash(apiKey);

            var client = (await clients.FindAsync(
                    c => c.KeyHash == hash && c.IsActive && !c.IsDeleted,
                    context.RequestAborted))
                .FirstOrDefault();

            if (client is null)
            {
                await RejectAsync(context);
                return;
            }

            var now = clock.UtcNow;

            if (client.LastUsedAtUtc is null || now - client.LastUsedAtUtc > TouchInterval)
            {
                client.Touch(now);
                await unitOfWork.SaveChangesAsync(context.RequestAborted);
            }

            context.Items[ClientItemKey] = client.Name;

            await _next(context);
        }

        private static bool IsExempt(PathString path)
            => path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase);

        private static Task RejectAsync(HttpContext context)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json; charset=utf-8";

            return context.Response.WriteAsync(
                """{"statusCode":401,"code":"api_key_invalid","message":"Geçersiz veya eksik API anahtarı."}""",
                context.RequestAborted);
        }
    }
}
