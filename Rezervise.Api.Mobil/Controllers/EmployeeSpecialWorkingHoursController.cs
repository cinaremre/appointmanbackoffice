using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Employees.Commands.CreateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.DeleteEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeSpecialWorkingHours;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// Çalışanın haftalık takvimini geçersiz kılan tarihe özel çalışma
    /// saatlerini yönetir. Onay/ret işlemleri işletme kapsamında
    /// <see cref="BusinessSpecialWorkingHoursController"/> altındadır.
    /// </summary>
    [ApiController]
    [Route("api/employees/{employeeId:guid}/special-working-hours")]
    [Authorize]
    public class EmployeeSpecialWorkingHoursController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ICurrentUserService _currentUser;

        public EmployeeSpecialWorkingHoursController(IMediator mediator, ICurrentUserService currentUser)
        {
            _mediator = mediator;
            _currentUser = currentUser;
        }

        /// <summary>
        /// İstek sahibinin kimliğini JWT'den çözer; gövde değerine güvenilmez.
        /// </summary>
        private IActionResult? ResolveCurrentUserId(out Guid userId)
        {
            if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            {
                userId = Guid.Empty;
                return Unauthorized(Result<Guid>.Failure(Error.Unauthorized("Auth.InvalidUser")));
            }

            userId = _currentUser.UserId.Value;
            return null;
        }

        /// <summary>
        /// Çalışanın tarihe özel çalışma saatlerini listeler.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(Result<List<EmployeeSpecialWorkingHourDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeSpecialWorkingHourDto>>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetSpecialWorkingHours(
            Guid employeeId,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            var result = await _mediator.Send(new GetEmployeeSpecialWorkingHoursQuery
            {
                EmployeeId = employeeId,
                StartDate = startDate,
                EndDate = endDate
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// Tarihe özel çalışma saati ekler (yalnızca işletme yöneticisi).
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CreateSpecialWorkingHour(
            Guid employeeId,
            [FromBody] EmployeeSpecialWorkingHourInput body)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new CreateEmployeeSpecialWorkingHourCommand
            {
                EmployeeId = employeeId,
                OwnerId = userId,
                Date = body.Date,
                StartTime = body.StartTime,
                EndTime = body.EndTime,
                BreakStartTime = body.BreakStartTime,
                BreakEndTime = body.BreakEndTime,
                IsClosed = body.IsClosed
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// Tarihe özel çalışma saatini günceller (yalnızca işletme yöneticisi).
        /// </summary>
        [HttpPut("{specialWorkingHourId:guid}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UpdateSpecialWorkingHour(
            Guid employeeId,
            Guid specialWorkingHourId,
            [FromBody] EmployeeSpecialWorkingHourInput body)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new UpdateEmployeeSpecialWorkingHourCommand
            {
                EmployeeId = employeeId,
                SpecialWorkingHourId = specialWorkingHourId,
                OwnerId = userId,
                Date = body.Date,
                StartTime = body.StartTime,
                EndTime = body.EndTime,
                BreakStartTime = body.BreakStartTime,
                BreakEndTime = body.BreakEndTime,
                IsClosed = body.IsClosed
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// Tarihe özel çalışma saatini siler (yalnızca işletme yöneticisi).
        /// </summary>
        [HttpDelete("{specialWorkingHourId:guid}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> DeleteSpecialWorkingHour(Guid employeeId, Guid specialWorkingHourId)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new DeleteEmployeeSpecialWorkingHourCommand
            {
                EmployeeId = employeeId,
                SpecialWorkingHourId = specialWorkingHourId,
                OwnerId = userId
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }
    }
}
