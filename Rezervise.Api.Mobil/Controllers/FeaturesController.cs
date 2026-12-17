using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Features.Commands.SetFeaturePreference;
using Rezervise.Application.Features.Features.Queries.GetMyFeatures;
using Rezervise.Application.Features.Features.Queries.GetMyFeatureUsage;
using Rezervise.Application.Features.Subscriptions.Queries.GetAddOnCatalog;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// İşletme bazlı özellik entitlement uçları (P0-3). Okuma sahip ve
    /// çalışanlara açıktır; tercih değiştirme yalnızca işletme sahibindedir.
    /// İşletme kapsamı handler içinde JWT'ye göre doğrulanır.
    /// </summary>
    [ApiController]
    [Route("api/features")]
    [Route("api/v2/features")]
    [Authorize]
    public class FeaturesController : ControllerBase
    {
        private readonly IMediator _mediator;

        public FeaturesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>İşletmenin etkin özellikleri, kaynağı, kotası ve eklenti bilgisi.</summary>
        [HttpGet]
        [ProducesResponseType(typeof(Result<IReadOnlyList<FeatureEntitlementDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetFeatures(
            [FromQuery] Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetMyFeaturesQuery { BusinessId = businessId }, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Satın alınabilir add-on kataloğu (aylık/yıllık net, KDV, dahil).</summary>
        [HttpGet("catalog")]
        [ProducesResponseType(typeof(Result<IReadOnlyList<AddOnCatalogItemDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetCatalog(
            [FromQuery] Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetAddOnCatalogQuery { BusinessId = businessId }, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>
        /// Opsiyonel özelliği açar/kapatır. Core özellikler 400
        /// FEATURE_CORE_IMMUTABLE ile reddedilir; hakkı olmayan özellik 403.
        /// </summary>
        [HttpPut("{code}/preference")]
        [ProducesResponseType(typeof(Result<FeatureEntitlementDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<FeatureEntitlementDto>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<FeatureEntitlementDto>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> SetPreference(
            string code,
            [FromQuery] Guid businessId,
            [FromBody] SetFeaturePreferenceRequest body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new SetFeaturePreferenceCommand
            {
                BusinessId = businessId,
                Code = code,
                Enabled = body.Enabled
            }, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Dönemsel metered kullanım (SMS/WhatsApp mesaj sayısı vb.).</summary>
        [HttpGet("usage")]
        [ProducesResponseType(typeof(Result<IReadOnlyList<FeatureUsageDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetUsage(
            [FromQuery] Guid businessId,
            [FromQuery] string? period,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetMyFeatureUsageQuery { BusinessId = businessId, Period = period },
                cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        private ObjectResult ErrorResult<T>(Result<T> result)
        {
            var status = result.Error!.Code switch
            {
                "FEATURE_NOT_ENABLED" or "FEATURE_NOT_IN_PLAN" or "FORBIDDEN"
                    => StatusCodes.Status403Forbidden,
                "FEATURE_QUOTA_EXCEEDED" => StatusCodes.Status409Conflict,
                "FEATURE_CORE_IMMUTABLE" => StatusCodes.Status400BadRequest,
                "UNAUTHORIZED" => StatusCodes.Status401Unauthorized,
                "NOT_FOUND" => StatusCodes.Status404NotFound,
                "INTERNAL_ERROR" => StatusCodes.Status500InternalServerError,
                _ => StatusCodes.Status400BadRequest
            };

            return StatusCode(status, result);
        }
    }
}
