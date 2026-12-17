using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervise.Application.Common.DTOs;
using Rezervise.BackOffice.Api.Common;
using Rezervise.Application.Features.Features.Queries.GetMyFeatures;
using Rezervise.Application.Features.Subscriptions.Queries.GetAddOnCatalog;
using Rezervise.Application.Features.Features.Queries.GetMyFeatureUsage;
using Rezervise.Application.Features.Features.Commands.SetFeaturePreference;
using Rezervise.Application.Features.Subscriptions.Commands.PurchaseFeatureAddOn;
using Rezervise.Application.Features.Subscriptions.Commands.CancelFeatureAddOn;
using Rezervise.Application.Features.Subscriptions.Commands.RevertAddOnCancellation;
using Rezervise.Application.Features.Subscriptions.Commands.ChangeAddOnQuantity;

namespace Rezervise.BackOffice.Api.Controllers.Owner;

[ApiController]
[Authorize(Roles = "BusinessOwner,Employee")]
[Route("api/v1/owner/businesses/{businessId:guid}")]
public class OwnerFeaturesController(IMediator mediator) : BackOfficeControllerBase
{
    /// <summary>Özellikleri ve mevcut kullanım haklarını listeler.</summary>
    [HttpGet("features")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> GetMyFeatures(Guid businessId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetMyFeaturesQuery
        {
            BusinessId = businessId
        }, ct);
        return AdminFailureResult.FailureOrNull(result) ?? OkEnvelope(result.Value!);
    }

    /// <summary>Eklenti mağazasını listeler.</summary>
    [HttpGet("addons")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> GetAddOnCatalog(Guid businessId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetAddOnCatalogQuery
        {
            BusinessId = businessId
        }, ct);
        return AdminFailureResult.FailureOrNull(result) ?? OkEnvelope(result.Value!);
    }

    /// <summary>Dönem kullanımını gösterir.</summary>
    [HttpGet("features/usage")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> GetMyFeatureUsage(Guid businessId, [FromQuery] string? period, CancellationToken ct)
    {
        var result = await mediator.Send(new GetMyFeatureUsageQuery
        {
            BusinessId = businessId,
            Period = period
        }, ct);
        return AdminFailureResult.FailureOrNull(result) ?? OkEnvelope(result.Value!);
    }

    /// <summary>Faturalamayı değiştirmeden özelliği açar veya kapatır.</summary>
    [HttpPut("features/{code}/preference")]
    [Authorize(Roles = "BusinessOwner")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> SetFeaturePreference(Guid businessId, string code, [FromBody] SetFeaturePreferenceRequest body, CancellationToken ct)
    {
        var result = await mediator.Send(new SetFeaturePreferenceCommand
        {
            BusinessId = businessId,
            Code = code,
            Enabled = body.Enabled
        }, ct);
        return AdminFailureResult.FailureOrNull(result) ?? OkEnvelope(result.Value!);
    }

    /// <summary>Abonelik dönemine uygun eklentiyi satın alır.</summary>
    [HttpPost("addons")]
    [Authorize(Roles = "BusinessOwner")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> PurchaseFeatureAddOn(Guid businessId, [FromBody] PurchaseFeatureAddOnCommand body, CancellationToken ct)
    {
        var result = await mediator.Send(new PurchaseFeatureAddOnCommand
        {
            IdempotencyKey = HttpContext?.Request.Headers["Idempotency-Key"].ToString(),
            BusinessId = businessId,
            FeatureCode = body.FeatureCode,
            Quantity = body.Quantity,
            BillingPeriod = body.BillingPeriod
        }, ct);
        return AdminFailureResult.FailureOrNull(result) ?? OkEnvelope(result.Value!);
    }

    /// <summary>İptali dönem sonuna planlar.</summary>
    [HttpDelete("addons/{id:guid}")]
    [Authorize(Roles = "BusinessOwner")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> CancelFeatureAddOn(Guid businessId, Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new CancelFeatureAddOnCommand
        {
            BusinessId = businessId,
            AddOnId = id
        }, ct);
        return AdminFailureResult.FailureOrNull(result) ?? OkEnvelope(result.Value!);
    }

    /// <summary>Planlanan iptali geri alır.</summary>
    [HttpPost("addons/{id:guid}/restore")]
    [Authorize(Roles = "BusinessOwner")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> RevertAddOnCancellation(Guid businessId, Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new RevertAddOnCancellationCommand
        {
            BusinessId = businessId,
            AddOnId = id
        }, ct);
        return AdminFailureResult.FailureOrNull(result) ?? OkEnvelope(result.Value!);
    }

    /// <summary>Kotalı eklentinin adedini değiştirir.</summary>
    [HttpPut("addons/{id:guid}/quantity")]
    [Authorize(Roles = "BusinessOwner")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> ChangeAddOnQuantity(Guid businessId, Guid id, [FromBody] ChangeAddOnQuantityCommand body, CancellationToken ct)
    {
        var result = await mediator.Send(new ChangeAddOnQuantityCommand
        {
            BusinessId = businessId,
            AddOnId = id,
            Quantity = body.Quantity
        }, ct);
        return AdminFailureResult.FailureOrNull(result) ?? OkEnvelope(result.Value!);
    }
}
