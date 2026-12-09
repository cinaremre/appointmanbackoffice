using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Employees.Commands.ApproveTimeOff;
using Rezervise.Application.Features.Employees.Commands.CancelTimeOff;
using Rezervise.Application.Features.Employees.Commands.CreateTimeOff;
using Rezervise.Application.Features.Employees.Commands.DeleteTimeOff;
using Rezervise.Application.Features.Employees.Commands.RejectTimeOff;
using Rezervise.Application.Features.Employees.Commands.UpdateTimeOff;
using Rezervise.Application.Features.Employees.Queries.GetTimeOffById;
using Rezervise.Application.Features.Employees.Queries.GetTimeOffs;
using Rezervise.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// Çalışan izinlerini (tam gün veya saatlik) yönetir. Tüm işlemler
    /// <c>api/employees/{employeeId}/leaves</c> kaynağı altında toplanmıştır.
    /// </summary>
    [ApiController]
    [Route("api/employees/{employeeId:guid}/leaves")]
    [Authorize]
    public class EmployeeLeavesController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ICurrentUserService _currentUser;

        public EmployeeLeavesController(IMediator mediator, ICurrentUserService currentUser)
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
        /// Çalışana izin ekler. Yönetici her çalışana, normal çalışan yalnızca
        /// kendisine izin ekleyebilir. Tam gün veya saatlik izin desteklenir.
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CreateLeave(Guid employeeId, [FromBody] EmployeeLeaveRequest body)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new CreateTimeOffCommand
            {
                EmployeeId = employeeId,
                OwnerId = userId,
                StartDate = body.StartDate,
                EndDate = body.EndDate,
                IsFullDay = body.IsFullDay,
                Type = body.Type,
                Reason = body.Reason
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// Çalışanın izinlerini listeler. Tarih aralığı ve durum filtreleri opsiyoneldir.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(Result<List<EmployeeTimeOffDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeTimeOffDto>>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetLeaves(
            Guid employeeId,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] EnumTimeOffStatus? status = null)
        {
            var result = await _mediator.Send(new GetTimeOffsQuery
            {
                EmployeeId = employeeId,
                StartDate = startDate,
                EndDate = endDate,
                Status = status
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// Tek bir izin kaydını getirir.
        /// </summary>
        [HttpGet("{leaveId:guid}")]
        [ProducesResponseType(typeof(Result<EmployeeTimeOffDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<EmployeeTimeOffDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetLeave(Guid employeeId, Guid leaveId)
        {
            var result = await _mediator.Send(new GetTimeOffByIdQuery
            {
                EmployeeId = employeeId,
                TimeOffId = leaveId
            });

            return result.IsSuccess ? Ok(result) : NotFound(result);
        }

        /// <summary>
        /// Başlamamış ve onay bekleyen bir izni düzenler.
        /// </summary>
        [HttpPut("{leaveId:guid}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UpdateLeave(Guid employeeId, Guid leaveId, [FromBody] EmployeeLeaveRequest body)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new UpdateTimeOffCommand
            {
                EmployeeId = employeeId,
                TimeOffId = leaveId,
                OwnerId = userId,
                StartDate = body.StartDate,
                EndDate = body.EndDate,
                IsFullDay = body.IsFullDay,
                Type = body.Type,
                Reason = body.Reason
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// Başlamamış bir izni siler. Yönetici her çalışanın, normal çalışan
        /// kendi iznini silebilir.
        /// </summary>
        [HttpDelete("{leaveId:guid}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> DeleteLeave(Guid employeeId, Guid leaveId)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new DeleteTimeOffCommand
            {
                EmployeeId = employeeId,
                TimeOffId = leaveId,
                OwnerId = userId
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// İzni onaylar. Yalnızca işletme sahibi/yöneticisi.
        /// </summary>
        [HttpPost("{leaveId:guid}/approve")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> ApproveLeave(Guid employeeId, Guid leaveId)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new ApproveTimeOffCommand
            {
                TimeOffId = leaveId,
                RequesterId = userId
            });

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "FORBIDDEN")
                return StatusCode(StatusCodes.Status403Forbidden, result);

            return BadRequest(result);
        }

        /// <summary>
        /// İzni reddeder. Yalnızca işletme sahibi/yöneticisi.
        /// </summary>
        [HttpPost("{leaveId:guid}/reject")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> RejectLeave(Guid employeeId, Guid leaveId)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new RejectTimeOffCommand
            {
                TimeOffId = leaveId,
                RequesterId = userId
            });

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "FORBIDDEN")
                return StatusCode(StatusCodes.Status403Forbidden, result);

            return BadRequest(result);
        }

        /// <summary>
        /// İzni iptal eder. Başlamadan önce çalışan kendi iznini, yönetici her
        /// izni iptal edebilir; başladıktan sonra yalnızca yönetici.
        /// </summary>
        [HttpPost("{leaveId:guid}/cancel")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CancelLeave(Guid employeeId, Guid leaveId)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new CancelTimeOffCommand
            {
                EmployeeId = employeeId,
                TimeOffId = leaveId,
                OwnerId = userId
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// İzin oluşturma/güncelleme isteği gövdesi.
        /// </summary>
        public sealed class EmployeeLeaveRequest
        {
            public DateTime StartDate { get; init; }
            public DateTime EndDate { get; init; }
            public bool IsFullDay { get; init; }
            public EnumTimeOffType Type { get; init; }
            public string? Reason { get; init; }
        }
    }
}
