using Rezervise.Application.Features.Owner.Subscriptions.Commands.CancelAutoPaymentMandate;
using Rezervise.Application.Features.Owner.Subscriptions.Commands.CreateAutoPaymentMandate;
using Rezervise.Application.Features.Owner.Subscriptions.Queries.GetAutoPaymentMandates;
using Rezervise.Application.Features.Subscriptions.Queries.GetMySubscription;
using Rezervise.Application.Features.Subscriptions.Queries.GetMySubscriptionPayments;
using Rezervise.BackOffice.Api.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.BackOffice.Api.Controllers.Owner
{
    /// <summary>
    /// İşletme sahibinin abonelik uçları: abonelik özeti, ödeme geçmişi ve
    /// otomatik ödeme talimatı oluşturma/iptal. Sahiplik handler içindeki
    /// OwnerScope ile doğrulanır.
    /// </summary>
    [ApiController]
    [Authorize(Roles = "BusinessOwner")]
    [Route("api/v1/owner")]
    public class OwnerSubscriptionController : BackOfficeControllerBase
    {
        private readonly IMediator _mediator;

        public OwnerSubscriptionController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("businesses/{businessId:guid}/subscription")]
        public async Task<IActionResult> GetSubscription(
            Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetMySubscriptionQuery { BusinessId = businessId }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value);
        }

        [HttpGet("businesses/{businessId:guid}/subscription/payments")]
        public async Task<IActionResult> GetPayments(
            Guid businessId,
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

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkList(result.Value!.Items, result.Value.Page, result.Value.PageSize, result.Value.TotalCount);
        }

        [HttpGet("businesses/{businessId:guid}/subscription/mandates")]
        public async Task<IActionResult> GetMandates(
            Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetAutoPaymentMandatesQuery { BusinessId = businessId }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        [HttpPost("businesses/{businessId:guid}/subscription/mandates")]
        public async Task<IActionResult> CreateMandate(
            Guid businessId,
            [FromBody] CreateAutoPaymentMandateCommand command,
            CancellationToken cancellationToken)
        {
            command.BusinessId = businessId;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        [HttpDelete("businesses/{businessId:guid}/subscription/mandates/{mandateId:guid}")]
        public async Task<IActionResult> CancelMandate(
            Guid businessId,
            Guid mandateId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelAutoPaymentMandateCommand
            {
                BusinessId = businessId,
                MandateId = mandateId
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }
    }
}
