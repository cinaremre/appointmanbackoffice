using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.ChangeSubscriptionStatus;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.ExtendSubscriptionTrial;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.MarkBillingQueueInvoiced;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.SetSubscriptionPlanPrice;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.TriggerPriceChangeNotification;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.UpdateSubscriptionPlanPrice;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.UpdateTrialDefaultDays;
using Rezervise.Application.Features.Admin.Subscriptions.Queries.GetBillingQueue;
using Rezervise.Application.Features.Admin.Subscriptions.Queries.GetSubscriptionById;
using Rezervise.Application.Features.Admin.Subscriptions.Queries.GetSubscriptionSettings;
using Rezervise.BackOffice.Api.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.BackOffice.Api.Controllers
{
    /// <summary>
    /// Abonelik fiyatlandırma, faturalandırma kuyruğu, trial uzatma ve
    /// fiyat değişikliği bildirimi uçları. Tüm yazma işlemleri denetim
    /// kaydı üretir.
    /// </summary>
    [ApiController]
    [Authorize]
    [Route("api/v1/admin")]
    public class AdminSubscriptionBillingController : BackOfficeControllerBase
    {
        private readonly IMediator _mediator;

        public AdminSubscriptionBillingController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>Plana yeni fiyat satırı ekler (KDV hariç veya dahil).</summary>
        [HttpPost("subscription-plans/{planId:guid}/prices")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public async Task<IActionResult> SetPrice(
            Guid planId,
            [FromBody] SetSubscriptionPlanPriceCommand command,
            CancellationToken cancellationToken)
        {
            command.PlanId = planId;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Mevcut fiyat satırını günceller.</summary>
        [HttpPut("subscription-prices/{priceId:guid}")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public async Task<IActionResult> UpdatePrice(
            Guid priceId,
            [FromBody] UpdateSubscriptionPlanPriceCommand command,
            CancellationToken cancellationToken)
        {
            command.PriceId = priceId;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Ödemesi alınmış, faturası kesilecek aboneler.</summary>
        [HttpGet("subscription-billing-queue")]
        [Authorize(Policy = AdminPermissions.SubscriptionRead)]
        public async Task<IActionResult> GetBillingQueue(
            [FromQuery] bool? includeInvoiced,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetBillingQueueQuery
            {
                IncludeInvoiced = includeInvoiced ?? false,
                Page = page ?? 1,
                PageSize = pageSize ?? 50
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkList(result.Value!.Items, result.Value.Page, result.Value.PageSize, result.Value.TotalCount);
        }

        /// <summary>Faturayı kesildi olarak işaretler.</summary>
        [HttpPost("subscription-billing-queue/{paymentId:guid}/invoice")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public async Task<IActionResult> MarkInvoiced(
            Guid paymentId,
            [FromBody] MarkBillingQueueInvoicedCommand command,
            CancellationToken cancellationToken)
        {
            command.PaymentId = paymentId;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Abonelik detayı.</summary>
        [HttpGet("subscriptions/{subscriptionId:guid}")]
        [Authorize(Policy = AdminPermissions.SubscriptionRead)]
        public async Task<IActionResult> GetSubscription(
            Guid subscriptionId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetSubscriptionByIdQuery { SubscriptionId = subscriptionId },
                cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Trial süresini uzatır (gerekçe zorunlu, loglanır).</summary>
        [HttpPost("subscriptions/{subscriptionId:guid}/trial/extend")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public async Task<IActionResult> ExtendTrial(
            Guid subscriptionId,
            [FromBody] ExtendSubscriptionTrialCommand command,
            CancellationToken cancellationToken)
        {
            command.SubscriptionId = subscriptionId;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Aboneliği ay sonu itibarıyla iptal eder.</summary>
        [HttpPost("subscriptions/{subscriptionId:guid}/cancel")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public Task<IActionResult> Cancel(
            Guid subscriptionId,
            [FromBody] ChangeSubscriptionStatusCommand command,
            CancellationToken cancellationToken)
            => ChangeStatus(subscriptionId, AdminSubscriptionAction.Cancel, command, cancellationToken);

        /// <summary>Aboneliği askıya alır.</summary>
        [HttpPost("subscriptions/{subscriptionId:guid}/suspend")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public Task<IActionResult> Suspend(
            Guid subscriptionId,
            [FromBody] ChangeSubscriptionStatusCommand command,
            CancellationToken cancellationToken)
            => ChangeStatus(subscriptionId, AdminSubscriptionAction.Suspend, command, cancellationToken);

        /// <summary>Askıdaki aboneliği kaldığı yerden devam ettirir.</summary>
        [HttpPost("subscriptions/{subscriptionId:guid}/resume")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public Task<IActionResult> Resume(
            Guid subscriptionId,
            [FromBody] ChangeSubscriptionStatusCommand command,
            CancellationToken cancellationToken)
            => ChangeStatus(subscriptionId, AdminSubscriptionAction.Resume, command, cancellationToken);

        /// <summary>Abonelik sistem ayarları (varsayılan trial gün sayısı).</summary>
        [HttpGet("subscription-settings")]
        [Authorize(Policy = AdminPermissions.SubscriptionRead)]
        public async Task<IActionResult> GetSettings(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetSubscriptionSettingsQuery(), cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Varsayılan trial gün sayısını günceller (loglanır).</summary>
        [HttpPut("subscription-settings/trial-days")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public async Task<IActionResult> UpdateTrialDays(
            [FromBody] UpdateTrialDefaultDaysCommand command,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>
        /// Aylık fiyat değişikliğinden etkilenecek abonelere push tetikler.
        /// </summary>
        [HttpPost("subscription-plans/{planId:guid}/price-change-notification")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public async Task<IActionResult> TriggerPriceChangeNotification(
            Guid planId,
            [FromBody] TriggerPriceChangeNotificationCommand command,
            CancellationToken cancellationToken)
        {
            command.PlanId = planId;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        private async Task<IActionResult> ChangeStatus(
            Guid subscriptionId,
            AdminSubscriptionAction action,
            ChangeSubscriptionStatusCommand command,
            CancellationToken cancellationToken)
        {
            command.SubscriptionId = subscriptionId;
            command.Action = action;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }
    }
}
