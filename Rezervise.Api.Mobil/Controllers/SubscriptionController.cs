using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Subscriptions.Commands.AssignSubscription;
using Rezervise.Application.Features.Subscriptions.Commands.CancelFeatureAddOn;
using Rezervise.Application.Features.Subscriptions.Commands.CancelMySubscription;
using Rezervise.Application.Features.Subscriptions.Commands.ChangeAddOnQuantity;
using Rezervise.Application.Features.Subscriptions.Commands.ChangeSubscriptionPlan;
using Rezervise.Application.Features.Subscriptions.Commands.CreatePlan;
using Rezervise.Application.Features.Subscriptions.Commands.GrantFeatureOverride;
using Rezervise.Application.Features.Subscriptions.Commands.PurchaseFeatureAddOn;
using Rezervise.Application.Features.Subscriptions.Commands.PurchaseSubscription;
using Rezervise.Application.Features.Subscriptions.Commands.RequestSubscriptionRefund;
using Rezervise.Application.Features.Subscriptions.Commands.RevertAddOnCancellation;
using Rezervise.Application.Features.Subscriptions.Queries.GetAddOnCatalog;
using Rezervise.Application.Features.Subscriptions.Queries.GetAvailableSubscriptionPlans;
using Rezervise.Application.Features.Subscriptions.Queries.GetMyAddOns;
using Rezervise.Application.Features.Subscriptions.Queries.GetMySubscription;
using Rezervise.Application.Features.Subscriptions.Queries.GetMySubscriptionPayments;
using Rezervise.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// Abonelik ve özellik entitlement yönetimi (doküman Modül 14).
    /// Plan/paket yönetimi platform yöneticisine; satın alma, iptal ve
    /// ödeme/geçmiş uçları işletme sahibine açıktır.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Route("api/v2/[controller]")]
    [Authorize]
    public class SubscriptionController : ControllerBase
    {
        private readonly IMediator _mediator;

        public SubscriptionController(IMediator mediator)
        {
            _mediator = mediator;
        }

        // ===== Mobil: kullanıcı / işletme sahibi =====

        /// <summary>Geçerli tarihte satın alınabilir paketler ve fiyat dökümü.</summary>
        [HttpGet("plans")]
        public async Task<IActionResult> GetPlans(
            [FromQuery] EnumBillingPeriod? billingPeriod,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetAvailableSubscriptionPlansQuery { BillingPeriod = billingPeriod },
                cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>İşletmenin aboneliği (kilitli fiyat ve dönem bilgisiyle).</summary>
        [HttpGet("me")]
        public async Task<IActionResult> GetMySubscription(
            [FromQuery] Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetMySubscriptionQuery { BusinessId = businessId },
                cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Mobil ödeme ile abonelik satın alma / yenileme.</summary>
        [HttpPost("purchase")]
        public async Task<IActionResult> Purchase(
            [FromBody] PurchaseSubscriptionCommand command,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Abonelik ödeme ve iade geçmişi.</summary>
        [HttpGet("me/payments")]
        public async Task<IActionResult> GetMyPayments(
            [FromQuery] Guid businessId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMySubscriptionPaymentsQuery
            {
                BusinessId = businessId,
                FromDate = fromDate,
                ToDate = toDate,
                Page = page ?? 1,
                PageSize = pageSize ?? 50
            }, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Aboneliği içinde bulunulan ayın sonu itibarıyla iptal eder.</summary>
        [HttpPost("me/cancel")]
        public async Task<IActionResult> Cancel(
            [FromBody] CancelMySubscriptionCommand command,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Yıllık abonelikte kullanılmayan tam aylar için iade talebi.</summary>
        [HttpPost("me/refund")]
        public async Task<IActionResult> Refund(
            [FromBody] RequestSubscriptionRefundCommand command,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>
        /// İşletmenin paketini üst veya alt pakete değiştirir. Üst pakette
        /// fark Masterpass ile tahsil edilir; aylık alt paket dönem sonuna
        /// planlanır, yıllık alt pakette kalan süre kredisi düşülür.
        /// </summary>
        [HttpPost("me/change-plan")]
        public async Task<IActionResult> ChangePlan(
            [FromBody] ChangeSubscriptionPlanCommand command,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>İşletmenin eklentileri (aktif, planlanan, plan tarafından kapsanan).</summary>
        [HttpGet("addons")]
        [ProducesResponseType(typeof(Result<IReadOnlyList<AddOnDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetAddOns(
            [FromQuery] Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetMyAddOnsQuery { BusinessId = businessId }, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Satın alınabilir eklenti kataloğu ve fiyatları.</summary>
        [HttpGet("addons/catalog")]
        [ProducesResponseType(typeof(Result<IReadOnlyList<AddOnCatalogItemDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetAddOnCatalog(
            [FromQuery] Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetAddOnCatalogQuery { BusinessId = businessId }, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Eklenti satın alır; dönem sonu mevcut abonelik dönemiyle hizalanır.</summary>
        [HttpPost("addons")]
        [ProducesResponseType(typeof(Result<PurchaseFeatureAddOnResultDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> PurchaseAddOn(
            [FromBody] PurchaseFeatureAddOnCommand command,
            CancellationToken cancellationToken)
        {
            command.IdempotencyKey = HttpContext?.Request.Headers["Idempotency-Key"].ToString();
            var result = await _mediator.Send(command, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Eklentiyi dönem sonunda iptal edilecek şekilde işaretler.</summary>
        [HttpDelete("addons/{id:guid}")]
        [ProducesResponseType(typeof(Result<CancelFeatureAddOnResultDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CancelAddOn(
            Guid id,
            [FromQuery] Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelFeatureAddOnCommand
            {
                BusinessId = businessId,
                AddOnId = id,
                Immediate = false
            }, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Dönem sonu için planlanan eklenti iptalini geri alır.</summary>
        [HttpPost("addons/{id:guid}/revert-cancel")]
        [ProducesResponseType(typeof(Result<AddOnDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RevertCancelAddOn(
            Guid id,
            [FromQuery] Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new RevertAddOnCancellationCommand
            {
                BusinessId = businessId,
                AddOnId = id
            }, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        /// <summary>Metered (mesaj kredili) eklentinin adedini günceller.</summary>
        [HttpPut("addons/{id:guid}/quantity")]
        [ProducesResponseType(typeof(Result<AddOnDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ChangeAddOnQuantity(
            Guid id,
            [FromQuery] Guid businessId,
            [FromBody] ChangeAddOnQuantityRequest body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ChangeAddOnQuantityCommand
            {
                BusinessId = businessId,
                AddOnId = id,
                Quantity = body.Quantity
            }, cancellationToken);

            return result.IsSuccess ? Ok(result) : ErrorResult(result);
        }

        // ===== Mobil: platform yöneticisi (mevcut akışlar) =====

        /// <summary>
        /// Yeni abonelik planı oluşturur ve özellik setini bağlar.
        /// </summary>
        [HttpPost("plan")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> CreatePlan([FromBody] CreatePlanCommand command)
        {
            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error!.Code == "FORBIDDEN")
                return Forbid();

            return BadRequest(result);
        }

        /// <summary>
        /// İşletmeye abonelik planı atar; eski aktif abonelik düşürülür.
        /// </summary>
        [HttpPost("assign")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> Assign([FromBody] AssignSubscriptionCommand command)
        {
            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error!.Code == "FORBIDDEN")
                return Forbid();

            return BadRequest(result);
        }

        /// <summary>
        /// İşletmeye özellik bazlı geçici erişim kararı (override) verir.
        /// </summary>
        [HttpPost("override")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> GrantOverride([FromBody] GrantFeatureOverrideCommand command)
        {
            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error!.Code == "FORBIDDEN")
                return Forbid();

            return BadRequest(result);
        }

        private ObjectResult ErrorResult<T>(Result<T> result)
        {
            var status = result.Error!.Code switch
            {
                "PROVIDER_NOT_CONFIGURED" or "PRICE_PERIOD_OVERLAP" or "CONFLICT"
                    or "EMPLOYEE_LIMIT_EXCEEDED" or "EMPLOYEE_REACTIVATION_NOT_ALLOWED"
                    or "PLAN_EMPLOYEE_LIMIT_EXCEEDED"
                    or "FEATURE_QUOTA_EXCEEDED" or "ADDON_ALREADY_ACTIVE"
                    or "ADDON_CANCEL_SCHEDULED" or "PLAN_CHANGE_BLOCKED" => StatusCodes.Status409Conflict,
                "FEATURE_NOT_ENABLED" or "FEATURE_NOT_IN_PLAN" => StatusCodes.Status403Forbidden,
                "ADDON_NOT_AVAILABLE" or "FEATURE_CORE_IMMUTABLE" => StatusCodes.Status400BadRequest,
                "SUBSCRIPTION_NOT_FOUND" or "NOT_FOUND" => StatusCodes.Status404NotFound,
                "FORBIDDEN" => StatusCodes.Status403Forbidden,
                "UNAUTHORIZED" => StatusCodes.Status401Unauthorized,
                "INTERNAL_ERROR" => StatusCodes.Status500InternalServerError,
                _ => StatusCodes.Status400BadRequest
            };

            return StatusCode(status, result);
        }
    }

    /// <summary>Eklenti adet güncelleme gövdesi.</summary>
    public class ChangeAddOnQuantityRequest
    {
        public int Quantity { get; set; }
    }
}
