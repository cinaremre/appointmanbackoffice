using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Employees.Commands.CreateEmployee;
using Rezervise.Application.Features.Employees.Commands.SetEmployeePermissions;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployee;
using Rezervise.Application.Features.Employees.Queries.GetAvailableEmployees;
using Rezervise.Application.Features.Employees.Queries.GetEmployeesByBusiness;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// İşletme kapsamlı çalışan işlemleri: listeleme, müsait çalışanlar,
    /// oluşturma, güncelleme ve self-servis yetki matrisi. Çalışanın tekil
    /// işlemleri <see cref="EmployeesController"/> altındadır.
    /// </summary>
    [ApiController]
    [Route("api/businesses/{businessId:guid}/employees")]
    [Authorize]
    public class BusinessEmployeesController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ICurrentUserService _currentUser;

        public BusinessEmployeesController(IMediator mediator, ICurrentUserService currentUser)
        {
            _mediator = mediator;
            _currentUser = currentUser;
        }

        /// <summary>
        /// Sahip ID'si her zaman JWT'den çözülür; gövde OwnerId değeri yetki kaynağı değildir.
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
        /// İşletmenin çalışanlarını getirir.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetEmployees(
            Guid businessId,
            [FromQuery] bool? isActive = null,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 10)
        {
            var result = await _mediator.Send(new GetEmployeesByBusinessQuery
            {
                BusinessId = businessId,
                IsActive = isActive,
                PageNumber = pageNumber,
                PageSize = pageSize
            });

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// Müsait çalışanları getirir (hizmet ve tarih filtreli).
        /// </summary>
        [HttpGet("available")]
        [HttpGet("/api/Employee/business/{businessId:guid}/available")]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetAvailableEmployees(
            Guid businessId,
            [FromQuery] Guid? serviceId = null,
            [FromQuery] DateTime? appointmentDate = null)
        {
            var result = await _mediator.Send(new GetAvailableEmployeesQuery
            {
                BusinessId = businessId,
                ServiceId = serviceId,
                AppointmentDate = appointmentDate
            });

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// İşletmeye yeni çalışan oluşturur.
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CreateEmployee(Guid businessId, [FromBody] CreateEmployeeCommand command)
        {
            // İşletme ve sahip kimliği güvenilir kaynaklardan alınır.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.BusinessId = businessId;
            command.OwnerId = userId;

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            // Personel limiti dolduysa istemci üst paket teklifi gösterebilsin.
            if (result.Error?.Code == "EMPLOYEE_LIMIT_EXCEEDED")
                return StatusCode(StatusCodes.Status409Conflict, result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışan bilgilerini günceller.
        /// </summary>
        [HttpPut("{employeeId:guid}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UpdateEmployee(
            Guid businessId,
            Guid employeeId,
            [FromBody] UpdateEmployeeCommand command)
        {
            // İşletme, çalışan ve sahip kimliği güvenilir kaynaklardan alınır.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.BusinessId = businessId;
            command.EmployeeId = employeeId;
            command.OwnerId = userId;

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışanın self-servis yetkilerini günceller. Null bırakılan alanlar
        /// mevcut değeri korur.
        /// </summary>
        [HttpPut("{employeeId:guid}/permissions")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> SetEmployeePermissions(
            Guid businessId,
            Guid employeeId,
            [FromBody] EmployeePermissionsRequest body)
        {
            var result = await _mediator.Send(new SetEmployeePermissionsCommand
            {
                BusinessId = businessId,
                EmployeeId = employeeId,
                CanListEmployees = body.CanListEmployees,
                CanManageOwnWorkingHours = body.CanManageOwnWorkingHours,
                CanManageOwnTimeOffs = body.CanManageOwnTimeOffs,
                CanManageOwnSpecialWorkingHours = body.CanManageOwnSpecialWorkingHours,
                SpecialWorkingHourApprovalRequired = body.SpecialWorkingHourApprovalRequired,
                CanCreateEmployee = body.CanCreateEmployee,
                CanCreateEmployeeAccount = body.CanCreateEmployeeAccount,
                CanEditAllWorkingHours = body.CanEditAllWorkingHours,
                CanAddLeaveForOthers = body.CanAddLeaveForOthers,
                CanEditOthersLeaves = body.CanEditOthersLeaves,
                CanEditOthersSpecialHours = body.CanEditOthersSpecialHours,
                CanEditOwnLeaves = body.CanEditOwnLeaves,
                RequireApprovalForOwnLeave = body.RequireApprovalForOwnLeave,
                Reason = body.Reason
            });

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "FORBIDDEN")
                return StatusCode(StatusCodes.Status403Forbidden, result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışan yetkileri güncelleme isteği. Null alanlar mevcut değeri korur.
        /// </summary>
        public sealed class EmployeePermissionsRequest
        {
            public bool? CanListEmployees { get; init; }
            public bool? CanManageOwnWorkingHours { get; init; }
            public bool? CanManageOwnTimeOffs { get; init; }
            public bool? CanManageOwnSpecialWorkingHours { get; init; }
            public bool? SpecialWorkingHourApprovalRequired { get; init; }
            public bool? CanCreateEmployee { get; init; }
            public bool? CanCreateEmployeeAccount { get; init; }
            public bool? CanEditAllWorkingHours { get; init; }
            public bool? CanAddLeaveForOthers { get; init; }
            public bool? CanEditOthersLeaves { get; init; }
            public bool? CanEditOthersSpecialHours { get; init; }
            public bool? CanEditOwnLeaves { get; init; }
            public bool? RequireApprovalForOwnLeave { get; init; }
            public string? Reason { get; init; }
        }
    }
}
