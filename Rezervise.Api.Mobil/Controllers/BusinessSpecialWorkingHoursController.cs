using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Employees.Commands.ApproveEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.RejectEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Queries.GetBusinessSpecialWorkingHours;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// İşletme kapsamında tarihe özel çalışma saatleri: tüm çalışanların
    /// kayıtlarını listeleme ve onay bekleyen kayıtları onaylama/reddetme.
    /// Çalışanın kendi kayıtları <see cref="EmployeeSpecialWorkingHoursController"/>
    /// altındadır. Yetki her zaman JWT sahibi üzerinden handler'da doğrulanır.
    /// </summary>
    [ApiController]
    [Route("api/businesses/{businessId:guid}")]
    [Authorize]
    public class BusinessSpecialWorkingHoursController : ControllerBase
    {
        private readonly IMediator _mediator;

        public BusinessSpecialWorkingHoursController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// İşletmenin tüm çalışanlarının tarihe özel çalışma saatlerini listeler.
        /// Mobil onay/takvim ekranı içindir; yalnızca işletme yöneticisi.
        /// </summary>
        [HttpGet("special-working-hours")]
        [ProducesResponseType(typeof(Result<List<BusinessSpecialWorkingHourDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<BusinessSpecialWorkingHourDto>>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetBusinessSpecialWorkingHours(
            Guid businessId,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            var result = await _mediator.Send(new GetBusinessSpecialWorkingHoursQuery
            {
                BusinessId = businessId,
                StartDate = startDate,
                EndDate = endDate
            });

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "FORBIDDEN")
                return StatusCode(StatusCodes.Status403Forbidden, result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışanın onay bekleyen özel çalışma saatini onaylar.
        /// Yalnızca işletme yöneticisi.
        /// </summary>
        [HttpPost("employees/{employeeId:guid}/special-working-hours/{specialWorkingHourId:guid}/approve")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> ApproveSpecialWorkingHour(
            Guid businessId,
            Guid employeeId,
            Guid specialWorkingHourId)
        {
            var result = await _mediator.Send(new ApproveEmployeeSpecialWorkingHourCommand
            {
                BusinessId = businessId,
                EmployeeId = employeeId,
                SpecialWorkingHourId = specialWorkingHourId
            });

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "FORBIDDEN")
                return StatusCode(StatusCodes.Status403Forbidden, result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışanın özel çalışma saatini reddeder (soft delete).
        /// Yalnızca işletme yöneticisi.
        /// </summary>
        [HttpPost("employees/{employeeId:guid}/special-working-hours/{specialWorkingHourId:guid}/reject")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> RejectSpecialWorkingHour(
            Guid businessId,
            Guid employeeId,
            Guid specialWorkingHourId,
            [FromBody] SpecialWorkingHourDecisionRequest? body)
        {
            var result = await _mediator.Send(new RejectEmployeeSpecialWorkingHourCommand
            {
                BusinessId = businessId,
                EmployeeId = employeeId,
                SpecialWorkingHourId = specialWorkingHourId,
                Reason = body?.Reason
            });

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "FORBIDDEN")
                return StatusCode(StatusCodes.Status403Forbidden, result);

            return BadRequest(result);
        }

        /// <summary>
        /// Özel çalışma saati onay/ret isteği gövdesi.
        /// </summary>
        public sealed class SpecialWorkingHourDecisionRequest
        {
            public string? Reason { get; init; }
        }
    }
}
