using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.BusinessSpecialClosures.Commands.CreateBusinessSpecialClosure;
using Rezervise.Application.Features.BusinessSpecialClosures.Commands.DeleteBusinessSpecialClosure;
using Rezervise.Application.Features.BusinessSpecialClosures.Commands.UpdateBusinessSpecialClosure;
using Rezervise.Application.Features.BusinessSpecialClosures.Queries.GetBusinessSpecialClosures;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// İşletmenin haftalık takvimini geçersiz kılan tarih bazlı özel
    /// kapanışlar. Yetki her zaman JWT sahibi üzerinden handler'da
    /// doğrulanır; mevcut randevular silinmez.
    /// </summary>
    [ApiController]
    [Route("api/business-special-closures")]
    [Authorize]
    public class BusinessSpecialClosureController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ICurrentUserService _currentUser;

        public BusinessSpecialClosureController(IMediator mediator, ICurrentUserService currentUser)
        {
            _mediator = mediator;
            _currentUser = currentUser;
        }

        private IActionResult? ResolveCurrentUserId()
        {
            if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                return Unauthorized(Result<Guid>.Failure(Error.Unauthorized("Auth.InvalidUser")));

            return null;
        }

        /// <summary>İşletmenin özel kapanışlarını listeler.</summary>
        [HttpGet("business/{businessId:guid}")]
        [ProducesResponseType(typeof(Result<List<BusinessSpecialClosureDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<BusinessSpecialClosureDto>>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetByBusiness(
            Guid businessId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate)
        {
            if (ResolveCurrentUserId() is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new GetBusinessSpecialClosuresQuery
            {
                BusinessId = businessId,
                FromDate = fromDate,
                ToDate = toDate
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>Yeni özel kapanış ekler.</summary>
        [HttpPost]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Create([FromBody] CreateBusinessSpecialClosureCommand command)
        {
            if (ResolveCurrentUserId() is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(command);
            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>Özel kapanışı günceller.</summary>
        [HttpPut("{id:guid}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdateBusinessSpecialClosureCommand command)
        {
            if (ResolveCurrentUserId() is { } unauthorized)
                return unauthorized;

            command.Id = id;
            var result = await _mediator.Send(command);
            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>Özel kapanışı kaldırır (soft delete).</summary>
        [HttpDelete("{id:guid}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Delete(Guid id)
        {
            if (ResolveCurrentUserId() is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new DeleteBusinessSpecialClosureCommand { Id = id });
            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }
    }
}
