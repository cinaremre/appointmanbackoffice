using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.AppUpdates.Queries.GetAppUpdateCheck;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// Mobil uygulama yardımcı uçları. Güncelleme kontrolü anonimdir;
    /// istemci platform ve mevcut sürümünü gönderir, sunucu aksiyonu hesaplar.
    /// </summary>
    [ApiController]
    [Route("api/app")]
    public class AppController : ControllerBase
    {
        private readonly IMediator _mediator;

        public AppController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Mobil uygulamanın güncel olup olmadığını kontrol eder.
        /// platform: "ios" veya "android"; version: "x.y.z" biçiminde sürüm.
        /// </summary>
        /// <param name="platform">İşletim sistemi platformu ("ios" / "android").</param>
        /// <param name="version">Uygulamanın mevcut sürümü ("1.0.0").</param>
        /// <returns>Sunucunun hesapladığı güncelleme aksiyonu ve bilgileri.</returns>
        [HttpGet("update-check")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(Result<AppUpdateCheckDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<AppUpdateCheckDto>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UpdateCheck(
            [FromQuery] string? platform,
            [FromQuery] string? version,
            CancellationToken cancellationToken)
        {
            var query = new GetAppUpdateCheckQuery
            {
                Platform = platform ?? string.Empty,
                Version = version ?? string.Empty
            };

            var result = await _mediator.Send(query, cancellationToken);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }
    }
}
