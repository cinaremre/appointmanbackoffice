using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Features.Admin.AppUpdates.Commands.UpsertAppUpdatePolicy;
using Rezervise.Application.Features.Admin.AppUpdates.Queries.GetAdminAppUpdatePolicies;
using Rezervise.BackOffice.Api.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.BackOffice.Api.Controllers
{
    /// <summary>
    /// Mobil uygulama sürüm kurallarının backoffice yönetimi.
    /// Platform başına tek kural tutulur; platform ve sürüm alanları
    /// kaydedildiği anda public update-check ucu yeni kuralı uygular.
    /// </summary>
    [ApiController]
    [Authorize]
    [Route("api/v1/admin")]
    public class AdminAppUpdateController : BackOfficeControllerBase
    {
        private readonly IMediator _mediator;

        public AdminAppUpdateController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>Tüm platform sürüm kurallarını listeler.</summary>
        [HttpGet("app-update-policies")]
        [Authorize(Policy = AdminPermissions.AppUpdateRead)]
        public async Task<IActionResult> GetPolicies(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAdminAppUpdatePoliciesQuery(), cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>
        /// Belirtilen platform için sürüm kuralını oluşturur veya günceller.
        /// </summary>
        [HttpPut("app-update-policies/{platform}")]
        [Authorize(Policy = AdminPermissions.AppUpdateManage)]
        public async Task<IActionResult> UpsertPolicy(
            string platform,
            [FromBody] UpsertAppUpdatePolicyCommand command,
            CancellationToken cancellationToken)
        {
            command.Platform = platform;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }
    }
}
