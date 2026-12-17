using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Domain.Common;

namespace Rezervise.Api.Common
{
    /// <summary>
    /// Controller/action seviyesinde özellik kapısı. İstekteki businessId
    /// (route, query veya gövde) üzerinden IFeatureAccessService kontrolü
    /// yapar; kapalıysa 403 FEATURE_NOT_ENABLED döner ve handler hiç çalışmaz.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class RequireFeatureAttribute : TypeFilterAttribute
    {
        public RequireFeatureAttribute(string featureCode)
            : base(typeof(RequireFeatureFilter))
        {
            Arguments = new object[] { featureCode };
        }
    }

    public sealed class RequireFeatureFilter : IAsyncActionFilter
    {
        private readonly string _featureCode;
        private readonly IFeatureAccessService _featureAccess;
        private readonly ICurrentUserService _currentUser;

        public RequireFeatureFilter(
            string featureCode,
            IFeatureAccessService featureAccess,
            ICurrentUserService currentUser)
        {
            _featureCode = featureCode;
            _featureAccess = featureAccess;
            _currentUser = currentUser;
        }

        public async Task OnActionExecutionAsync(
            ActionExecutingContext context,
            ActionExecutionDelegate next)
        {
            if (!_currentUser.IsAuthenticated)
            {
                context.Result = new ObjectResult(new
                {
                    isSuccess = false,
                    error = new { code = "UNAUTHORIZED", message = "Kimlik doğrulama gerekli." }
                })
                { StatusCode = StatusCodes.Status401Unauthorized };
                return;
            }

            var businessId = ResolveBusinessId(context);

            if (businessId is null || businessId == Guid.Empty)
            {
                // Kimlik tabanlı uçlarda MediatR kapısı işletmeyi gerçek kayıttan çözer.
                var executed = await next();
                if (executed.Result is ObjectResult { Value: Application.Common.Results.IResult resultBody } response)
                    response.StatusCode = resultBody.Error?.Code switch
                    {
                        "FEATURE_NOT_ENABLED" or "FORBIDDEN" => 403,
                        "FEATURE_QUOTA_EXCEEDED" => 409,
                        _ => response.StatusCode
                    };
                return;
            }

            // Yönetici platform çağrıları işletme kapısına takılmaz.
            if (_currentUser.IsInRole("Admin") || _currentUser.IsInRole("SuperAdmin"))
            {
                await next();
                return;
            }

            var result = await _featureAccess.EnsureEnabledAsync(
                businessId.Value, _featureCode, context.HttpContext.RequestAborted);

            if (result.IsFailure)
            {
                context.Result = new ObjectResult(new
                {
                    isSuccess = false,
                    error = new { code = result.Error!.Code, message = result.Error.Message }
                })
                { StatusCode = StatusCodes.Status403Forbidden };
                return;
            }

            await next();
        }

        private static Guid? ResolveBusinessId(ActionExecutingContext context)
        {
            foreach (var key in new[] { "businessId", "BusinessId" })
            {
                if (context.RouteData.Values.TryGetValue(key, out var routeValue)
                    && Guid.TryParse(routeValue?.ToString(), out var fromRoute))
                    return fromRoute;
            }

            if (context.ActionArguments.TryGetValue("businessId", out var argumentId) && argumentId is Guid bound)
                return bound;

            foreach (var argument in context.ActionArguments.Values)
            {
                if (argument is null)
                    continue;

                var property = argument.GetType().GetProperty("BusinessId");
                if (property?.GetValue(argument) is Guid fromBody && fromBody != Guid.Empty)
                    return fromBody;
            }

            return null;
        }
    }
}
