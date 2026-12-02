using System.Security.Claims;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Employees.Commands.ActivateEmployee;
using Rezervise.Application.Features.Employees.Commands.ApproveTimeOff;
using Rezervise.Application.Features.Employees.Commands.CreateEmployee;
using Rezervise.Application.Features.Employees.Commands.DeactivateEmployee;
using Rezervise.Application.Features.Employees.Commands.LinkEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.RejectTimeOff;
using Rezervise.Application.Features.Employees.Commands.RemoveEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployee;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetAvailableEmployees;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeAccount;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeById;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetEmployeesByBusiness;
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

        // ===== HELPER =====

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