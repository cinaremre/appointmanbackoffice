using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Features.Capacity;
using Rezervise.BackOffice.Api.Common;

namespace Rezervise.BackOffice.Api.Controllers;

[ApiController]
[Route("api/v1/admin/businesses/{businessId:guid}")]
[Authorize(Policy = AdminPermissions.FeatureManage)]
public sealed class AdminDiscoveryController(ISender sender) : BackOfficeControllerBase
{
    private async Task<IActionResult> Send(ManageBusiness request, CancellationToken ct)
    {
        var result = await sender.Send(request, ct);
        return AdminFailureResult.FailureOrNull(result) ?? OkEnvelope(result.Value);
    }

    /// <summary>Öne çıkarma, davet raporu ve yorum yanıtlarını getirir.</summary>
    [HttpGet("discovery"), ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> Summary(Guid businessId, CancellationToken ct) => Send(new(businessId, "summary"), ct);

    /// <summary>İşletmeyi öne çıkarma süresini ayarlar.</summary>
    [HttpPut("featured"), ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> Featured(Guid businessId, [FromBody] FeaturedInput input, CancellationToken ct) => Send(new(businessId, "featured", Input: input), ct);

    public record ReasonBody(string Reason);

    /// <summary>Yönetici istisnasını kaldırır.</summary>
    [HttpPost("feature-overrides/{id:guid}/revoke"), ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> Revoke(Guid businessId, Guid id, [FromBody] ReasonBody body, CancellationToken ct) => Send(new(businessId, "revoke", id, Reason: body.Reason), ct);

    /// <summary>İşletme yanıtını yayından kaldırır.</summary>
    [HttpPost("review-replies/{id:guid}/remove"), ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> Moderate(Guid businessId, Guid id, [FromBody] ReasonBody body, CancellationToken ct) => Send(new(businessId, "moderate", id, Reason: body.Reason), ct);
}
