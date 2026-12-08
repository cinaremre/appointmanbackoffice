using System.Security.Claims;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Employees.Commands.ActivateEmployee;
using Rezervise.Application.Features.Employees.Commands.ApproveEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.ApproveTimeOff;
using Rezervise.Application.Features.Employees.Commands.CancelTimeOff;
using Rezervise.Application.Features.Employees.Commands.CreateEmployee;
using Rezervise.Application.Features.Employees.Commands.CreateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.CreateTimeOff;
using Rezervise.Application.Features.Employees.Commands.DeactivateEmployee;
using Rezervise.Application.Features.Employees.Commands.DeleteEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.DeleteTimeOff;
using Rezervise.Application.Features.Employees.Commands.LinkEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.RejectEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.RejectTimeOff;
using Rezervise.Application.Features.Employees.Commands.RemoveEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.SetEmployeePermissions;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployee;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours;
using Rezervise.Application.Features.Employees.Commands.UpdateTimeOff;
using Rezervise.Application.Features.Employees.Queries.GetAvailableEmployees;
using Rezervise.Application.Features.Employees.Queries.GetBusinessSpecialWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeAccount;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeById;
using Rezervise.Application.Features.Employees.Queries.GetEmployeePermissions;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeSpecialWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetEmployeesByBusiness;
using Rezervise.Application.Features.Employees.Queries.GetTimeOffById;
using Rezervise.Application.Features.Employees.Queries.GetTimeOffs;
using Rezervise.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// İşletme çalışanları ile ilgili işlemleri yönetir.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class EmployeeController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ICurrentUserService _currentUser;

        public EmployeeController(IMediator mediator, ICurrentUserService currentUser)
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
        /// Yeni çalışan oluşturur.
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Create([FromBody] CreateEmployeeCommand command)
        {
            // OwnerId JWT'den gelir; gövde değerine güvenilmez.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.OwnerId = userId;

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışan bilgilerini günceller.
        /// </summary>
        [HttpPut]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Update([FromBody] UpdateEmployeeCommand command)
        {
            // OwnerId JWT'den gelir; gövde değerine güvenilmez.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.OwnerId = userId;

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışanı aktif eder.
        /// </summary>
        [HttpPost("{id}/activate")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Activate(Guid id, [FromBody] ActivateEmployeeCommand command)
        {
            // ID ve sahip kimliği güvenilir kaynaklardan alınır.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.EmployeeId = id;
            command.OwnerId = userId;
            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışanı pasif eder.
        /// </summary>
        [HttpPost("{id}/deactivate")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Deactivate(Guid id, [FromBody] DeactivateEmployeeCommand command)
        {
            // ID ve sahip kimliği güvenilir kaynaklardan alınır.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.EmployeeId = id;
            command.OwnerId = userId;
            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışan iznini onaylar.
        /// </summary>
        [HttpPost("{timeOffId}/approve")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> ApproveTimeOff(
            Guid timeOffId,
            [FromBody] ApproveTimeOffCommand command)
        {
            // JWT'den gelen kimlik gövdeye yazılan RequesterId'nin yerine geçer.
            var requesterId = GetRequesterId();
            if (requesterId == Guid.Empty)
                return Unauthorized(Result<Guid>.Failure(Error.Unauthorized("Auth.InvalidUser")));

            command.TimeOffId = timeOffId;
            command.RequesterId = requesterId;

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışan iznini reddeder.
        /// </summary>
        [HttpPost("{timeOffId}/reject")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> RejectTimeOff(
            Guid timeOffId,
            [FromBody] RejectTimeOffCommand command)
        {
            // JWT'den gelen kimlik gövdeye yazılan RequesterId'nin yerine geçer.
            var requesterId = GetRequesterId();
            if (requesterId == Guid.Empty)
                return Unauthorized(Result<Guid>.Failure(Error.Unauthorized("Auth.InvalidUser")));

            command.TimeOffId = timeOffId;
            command.RequesterId = requesterId;

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// ID'ye göre çalışan getirir.
        /// </summary>
        [HttpGet("{id}")]
        [ProducesResponseType(typeof(Result<EmployeeDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<EmployeeDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(Guid id)
        {
            var query = new GetEmployeeByIdQuery { EmployeeId = id };
            var result = await _mediator.Send(query);

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// İşletmeye göre çalışanları getirir.
        /// </summary>
        /// <summary>
        /// Çalışanın yetki matrisini döndürür. Çalışan kendi yetkilerini her
        /// zaman görebilir; başka çalışanın yetkileri için işletme yöneticisi
        /// veya çalışan listeleme yetkisi gerekir.
        /// </summary>
        [HttpGet("{id}/permissions")]
        [ProducesResponseType(typeof(Result<EmployeePermissionsDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<EmployeePermissionsDto>), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(Result<EmployeePermissionsDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetPermissions(Guid id)
        {
            var result = await _mediator.Send(new GetEmployeePermissionsQuery { EmployeeId = id });

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "FORBIDDEN")
                return StatusCode(StatusCodes.Status403Forbidden, result);

            return NotFound(result);
        }

        /// <summary>
        /// Çalışanın self-servis yetkilerini günceller. Mobil uygulamada yalnızca
        /// işletme yöneticisi bu ucu kullanır; kapsam ve yetki handler'da doğrulanır.
        /// Null bırakılan alanlar mevcut değeri korur.
        /// </summary>
        [HttpPut("~/api/businesses/{businessId}/employees/{employeeId}/permissions")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> SetPermissions(
            Guid businessId,
            Guid employeeId,
            [FromBody] SetEmployeePermissionsRequest body)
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

        [HttpGet("business/{businessId}")]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetByBusiness(
            Guid businessId,
            [FromQuery] bool? isActive = null,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 10)
        {
            var query = new GetEmployeesByBusinessQuery
            {
                BusinessId = businessId,
                IsActive = isActive,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
            var result = await _mediator.Send(query);

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// Müsait çalışanları getirir (hizmet ve tarih filtreli).
        /// </summary>
        [HttpGet("business/{businessId}/available")]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetAvailable(
            Guid businessId,
            [FromQuery] Guid? serviceId = null,
            [FromQuery] DateTime? appointmentDate = null)
        {
            var query = new GetAvailableEmployeesQuery
            {
                BusinessId = businessId,
                ServiceId = serviceId,
                AppointmentDate = appointmentDate
            };
            var result = await _mediator.Send(query);

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// Çalışanın kendi çalışma saatlerini getirir. Yönetici tüm çalışanların,
        /// normal çalışan yalnızca kendi çalışma saatlerini görüntüleyebilir.
        /// </summary>
        [HttpGet("{id}/working-hours")]
        [ProducesResponseType(typeof(Result<List<EmployeeWorkingHourDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeWorkingHourDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetWorkingHours(Guid id)
        {
            var query = new GetEmployeeWorkingHoursQuery { EmployeeId = id };
            var result = await _mediator.Send(query);

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// Çalışanın çalışma saatlerini topluca günceller (yalnızca işletme yöneticisi).
        /// </summary>
        [HttpPut("{id}/working-hours")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UpdateWorkingHours(Guid id, [FromBody] List<EmployeeWorkingHourInput> workingHours)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var command = new UpdateEmployeeWorkingHoursCommand
            {
                EmployeeId = id,
                OwnerId = userId,
                WorkingHours = workingHours ?? new List<EmployeeWorkingHourInput>()
            };

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Hesabı olmayan çalışana sonradan kullanıcı hesabı (kullanıcı adı + şifre) ekler.
        /// </summary>
        [HttpPost("{id}/account")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> LinkAccount(Guid id, [FromBody] LinkEmployeeAccountRequest body)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var command = new LinkEmployeeAccountCommand
            {
                EmployeeId = id,
                OwnerId = userId,
                Email = body?.Email ?? string.Empty,
                Password = body?.Password ?? string.Empty
            };

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışanın kullanıcı hesabı durumunu getirir.
        /// </summary>
        [HttpGet("{id}/account")]
        [ProducesResponseType(typeof(Result<EmployeeAccountDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<EmployeeAccountDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetAccount(Guid id)
        {
            var query = new GetEmployeeAccountQuery { EmployeeId = id };
            var result = await _mediator.Send(query);

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// Çalışanın kullanıcı hesabının bilgilerini (kullanıcı adı ve/veya şifre) günceller.
        /// </summary>
        [HttpPut("{id}/account")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UpdateAccount(Guid id, [FromBody] UpdateEmployeeAccountRequest? body)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var command = new UpdateEmployeeAccountCommand
            {
                EmployeeId = id,
                OwnerId = userId,
                Email = body?.Email,
                Password = body?.Password
            };

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışanın kullanıcı hesabı bağlantısını kaldırır ve hesabı devre dışı bırakır.
        /// Çalışan kaydı silinmez.
        /// </summary>
        [HttpDelete("{id}/account")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> RemoveAccount(Guid id)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var command = new RemoveEmployeeAccountCommand
            {
                EmployeeId = id,
                OwnerId = userId
            };

            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        // ===== İZİN (LEAVE) ENDPOINT'LERİ =====

        /// <summary>
        /// Çalışana izin ekler. Yönetici her çalışana, normal çalışan yalnızca
        /// kendisine izin ekleyebilir. Tam gün veya saatlik izin desteklenir.
        /// </summary>
        [HttpPost("~/api/employees/{employeeId}/leaves")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CreateLeave(Guid employeeId, [FromBody] LeaveRequest body)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var command = new CreateTimeOffCommand
            {
                EmployeeId = employeeId,
                OwnerId = userId,
                StartDate = body.StartDate,
                EndDate = body.EndDate,
                IsFullDay = body.IsFullDay,
                Type = body.Type,
                Reason = body.Reason
            };

            var result = await _mediator.Send(command);

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// Çalışanın izinlerini listeler. Tarih aralığı (startDate/endDate) ve
        /// durum filtreleri opsiyoneldir.
        /// </summary>
        [HttpGet("~/api/employees/{employeeId}/leaves")]
        [ProducesResponseType(typeof(Result<List<EmployeeTimeOffDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeTimeOffDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetLeaves(
            Guid employeeId,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] EnumTimeOffStatus? status = null)
        {
            var query = new GetTimeOffsQuery
            {
                EmployeeId = employeeId,
                StartDate = startDate,
                EndDate = endDate,
                Status = status
            };

            var result = await _mediator.Send(query);

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// Tek bir izin kaydını getirir.
        /// </summary>
        [HttpGet("~/api/employees/{employeeId}/leaves/{leaveId}")]
        [ProducesResponseType(typeof(Result<EmployeeTimeOffDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<EmployeeTimeOffDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetLeave(Guid employeeId, Guid leaveId)
        {
            var query = new GetTimeOffByIdQuery
            {
                EmployeeId = employeeId,
                TimeOffId = leaveId
            };

            var result = await _mediator.Send(query);

            return result.IsSuccess ? Ok(result) : NotFound(result);
        }

        /// <summary>
        /// Başlamamış ve onay bekleyen bir izni düzenler.
        /// </summary>
        [HttpPut("~/api/employees/{employeeId}/leaves/{leaveId}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UpdateLeave(Guid employeeId, Guid leaveId, [FromBody] LeaveRequest body)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var command = new UpdateTimeOffCommand
            {
                EmployeeId = employeeId,
                TimeOffId = leaveId,
                OwnerId = userId,
                StartDate = body.StartDate,
                EndDate = body.EndDate,
                IsFullDay = body.IsFullDay,
                Type = body.Type,
                Reason = body.Reason
            };

            var result = await _mediator.Send(command);

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// Başlamamış bir izni siler. Yönetici her çalışanın, normal çalışan
        /// kendi iznini silebilir.
        /// </summary>
        [HttpDelete("~/api/employees/{employeeId}/leaves/{leaveId}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> DeleteLeave(Guid employeeId, Guid leaveId)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var command = new DeleteTimeOffCommand
            {
                EmployeeId = employeeId,
                TimeOffId = leaveId,
                OwnerId = userId
            };

            var result = await _mediator.Send(command);

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// İzni onaylar. Yalnızca işletme sahibi/yöneticisi.
        /// </summary>
        [HttpPost("~/api/employees/{employeeId}/leaves/{leaveId}/approve")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ApproveLeave(Guid employeeId, Guid leaveId)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new ApproveTimeOffCommand
            {
                TimeOffId = leaveId,
                RequesterId = userId
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// İzni reddeder. Yalnızca işletme sahibi/yöneticisi.
        /// </summary>
        [HttpPost("~/api/employees/{employeeId}/leaves/{leaveId}/reject")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> RejectLeave(Guid employeeId, Guid leaveId)
        {
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            var result = await _mediator.Send(new RejectTimeOffCommand
            {
                TimeOffId = leaveId,
                RequesterId = userId
            });

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        /// <summary>
        /// İzni iptal eder. Başlamadan önce çalışan kendi iznini, yönetici her
        /// izni iptal edebilir; başladıktan sonra yalnızca yönetici.
        /// </summary>
        [HttpPost("~/api/employees/{employeeId}/leaves/{leaveId}/cancel")]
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

        // ===== TARİHE ÖZEL ÇALIŞMA SAATİ / SCHEDULE OVERRIDE ENDPOINT'LERİ =====
        // Hem /schedule-overrides hem de eski /special-working-hours yolu desteklenir.

        /// <summary>
        /// Çalışanın tarihe özel çalışma saatlerini listeler.
        /// </summary>
        [HttpGet("~/api/employees/{employeeId}/schedule-overrides")]
        [HttpGet("~/api/employees/{employeeId}/special-working-hours")]
        [ProducesResponseType(typeof(Result<List<EmployeeSpecialWorkingHourDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeSpecialWorkingHourDto>>), StatusCodes.Status404NotFound)]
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
        [HttpPost("~/api/employees/{employeeId}/schedule-overrides")]
        [HttpPost("~/api/employees/{employeeId}/special-working-hours")]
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
        [HttpPut("~/api/employees/{employeeId}/schedule-overrides/{specialWorkingHourId}")]
        [HttpPut("~/api/employees/{employeeId}/special-working-hours/{specialWorkingHourId}")]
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
        [HttpDelete("~/api/employees/{employeeId}/schedule-overrides/{specialWorkingHourId}")]
        [HttpDelete("~/api/employees/{employeeId}/special-working-hours/{specialWorkingHourId}")]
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

        /// <summary>
        /// İşletmenin tüm çalışanlarının tarihe özel çalışma saatlerini listeler.
        /// Mobil onay/takvim ekranı içindir; yalnızca işletme yöneticisi.
        /// </summary>
        [HttpGet("~/api/businesses/{businessId}/special-working-hours")]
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
        /// Çalışanın onay bekleyen özel çalışma saatini onaylar. Yalnızca işletme yöneticisi.
        /// </summary>
        [HttpPost("~/api/businesses/{businessId}/employees/{employeeId}/special-working-hours/{specialWorkingHourId}/approve")]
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
        /// Çalışanın özel çalışma saatini reddeder (soft delete). Yalnızca işletme yöneticisi.
        /// </summary>
        [HttpPost("~/api/businesses/{businessId}/employees/{employeeId}/special-working-hours/{specialWorkingHourId}/reject")]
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

        // ===== HELPER =====

        /// <summary>
        /// Çalışan yetkileri güncelleme isteği. Null alanlar mevcut değeri korur.
        /// </summary>
        public sealed class SetEmployeePermissionsRequest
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

        /// <summary>Özel çalışma saati onay/ret isteği gövdesi.</summary>
        public sealed class SpecialWorkingHourDecisionRequest
        {
            public string? Reason { get; init; }
        }

        /// <summary>İzin oluşturma/güncelleme isteği gövdesi.</summary>
        public sealed class LeaveRequest
        {
            public DateTime StartDate { get; init; }
            public DateTime EndDate { get; init; }
            public bool IsFullDay { get; init; }
            public EnumTimeOffType Type { get; init; }
            public string? Reason { get; init; }
        }

        /// <summary>Hesap ekleme isteği gövdesi.</summary>
        public sealed class LinkEmployeeAccountRequest
        {
            public string? Email { get; init; }
            public string? Password { get; init; }
        }

        /// <summary>Hesap güncelleme isteği gövdesi.</summary>
        public sealed class UpdateEmployeeAccountRequest
        {
            public string? Email { get; init; }
            public string? Password { get; init; }
        }

        /// <summary>
        /// AppointmentsController ile aynı şekilde JWT claim'lerinden istek sahibini okur.
        /// </summary>
        private Guid GetRequesterId()
        {
            var userIdClaim = User.FindFirst("userId")?.Value
                ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst(ClaimTypes.Name)?.Value;

            if (string.IsNullOrEmpty(userIdClaim))
                return Guid.Empty;

            return Guid.TryParse(userIdClaim, out var userId) ? userId : Guid.Empty;
        }
    }
}