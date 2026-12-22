using System.Text.Json.Serialization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Employees.Commands.ActivateEmployee;
using Rezervise.Application.Features.Employees.Commands.DeactivateEmployee;
using Rezervise.Application.Features.Employees.Commands.LinkEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.RemoveEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeServices;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeAccount;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeById;
using Rezervise.Application.Features.Employees.Queries.GetEmployeePermissions;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeServices;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeWorkingHours;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// Çalışan kaynağı üzerindeki tekil işlemler: durum değiştirme, yetki
    /// görüntüleme, haftalık çalışma saatleri ve kullanıcı hesabı.
    /// İşletme kapsamlı liste, oluşturma ve güncelleme işlemleri
    /// <see cref="BusinessEmployeesController"/> altındadır.
    /// </summary>
    [ApiController]
    [Route("api/employees")]
    [Authorize]
    public class EmployeesController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ICurrentUserService _currentUser;

        public EmployeesController(IMediator mediator, ICurrentUserService currentUser)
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
        /// ID'ye göre çalışan getirir.
        /// </summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(Result<EmployeeDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<EmployeeDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(Guid id)
        {
            var result = await _mediator.Send(new GetEmployeeByIdQuery { EmployeeId = id });

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// Çalışanı aktif eder. İşletme sahibinin kendi çalışan kaydı pasif
        /// durumdayken de yeniden aktifleştirilebilir; diğer işten ayrılmış
        /// personel için 409 Conflict ve EMPLOYEE_REACTIVATION_NOT_ALLOWED döner.
        /// </summary>
        [HttpPost("{id:guid}/activate")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Activate(Guid id, [FromBody] ActivateEmployeeCommand command)
        {
            // ID ve sahip kimligi guvenilir kaynaklardan alinir.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.EmployeeId = id;
            command.OwnerId = userId;
            var result = await _mediator.Send(command);

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "EMPLOYEE_REACTIVATION_NOT_ALLOWED")
                return StatusCode(StatusCodes.Status409Conflict, result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışanı pasif eder. Ayrılan personel yeniden aktifleştirilemez;
        /// pasifleştirme sonrası aktif personel sayısı paket kapasitesinin
        /// altına düşerse alt paket önerisi döner.
        /// </summary>
        [HttpPost("{id:guid}/deactivate")]
        [ProducesResponseType(typeof(Result<EmployeeDeactivationResultDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<EmployeeDeactivationResultDto>), StatusCodes.Status400BadRequest)]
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
        /// Çalışanın yetki matrisini döndürür. Çalışan kendi yetkilerini her
        /// zaman görebilir; başka çalışanın yetkileri için işletme yöneticisi
        /// veya çalışan listeleme yetkisi gerekir.
        /// </summary>
        [HttpGet("{id:guid}/permissions")]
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
        /// Çalışanın haftalık çalışma saatlerini getirir. Yönetici tüm
        /// çalışanların, normal çalışan yalnızca kendi saatlerini görüntüleyebilir.
        /// </summary>
        [HttpGet("{id:guid}/working-hours")]
        [ProducesResponseType(typeof(Result<List<EmployeeWorkingHourDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeWorkingHourDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetWorkingHours(Guid id)
        {
            var result = await _mediator.Send(new GetEmployeeWorkingHoursQuery { EmployeeId = id });

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// Çalışanın verebildiği hizmetleri getirir. İşletme yöneticisi her
        /// çalışanı, normal çalışan yalnızca kendi listesini görebilir.
        /// </summary>
        [HttpGet("{employeeId:guid}/services")]
        [HttpGet("/api/Employee/{employeeId:guid}/services")]
        [ProducesResponseType(typeof(Result<List<ServiceDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<ServiceDto>>), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(Result<List<ServiceDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetServices(Guid employeeId)
        {
            var result = await _mediator.Send(new GetEmployeeServicesQuery
            {
                EmployeeId = employeeId
            });

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "FORBIDDEN")
                return StatusCode(StatusCodes.Status403Forbidden, result);

            if (result.Error?.Code == "UNAUTHORIZED")
                return Unauthorized(result);

            return NotFound(result);
        }

        /// <summary>
        /// Çalışanın hizmet listesini verilen listeyle eşitler. Yalnızca
        /// işletme yöneticisi kullanabilir; diğer çalışanların bağlarına
        /// dokunulmaz.
        /// </summary>
        [HttpPut("{employeeId:guid}/services")]
        [HttpPut("/api/Employee/{employeeId:guid}/services")]
        [ProducesResponseType(typeof(Result<List<Guid>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<Guid>>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<List<Guid>>), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(Result<List<Guid>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateServices(
            Guid employeeId,
            [FromBody] UpdateEmployeeServicesRequest body)
        {
            var result = await _mediator.Send(new UpdateEmployeeServicesCommand
            {
                EmployeeId = employeeId,
                ServiceIds = body.ServiceIds
            });

            if (result.IsSuccess)
                return Ok(result);

            if (result.Error?.Code == "FORBIDDEN")
                return StatusCode(StatusCodes.Status403Forbidden, result);

            if (result.Error?.Code == "UNAUTHORIZED")
                return Unauthorized(result);

            if (result.Error?.Code == "NOT_FOUND")
                return NotFound(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Çalışanın haftalık çalışma saatlerini topluca günceller
        /// (yalnızca işletme yöneticisi).
        /// </summary>
        [HttpPut("{id:guid}/working-hours")]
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
        /// Hesabı olmayan çalışana sonradan kullanıcı hesabı (e-posta + şifre) ekler.
        /// </summary>
        [HttpPost("{id:guid}/account")]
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
        [HttpGet("{id:guid}/account")]
        [ProducesResponseType(typeof(Result<EmployeeAccountDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<EmployeeAccountDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetAccount(Guid id)
        {
            var result = await _mediator.Send(new GetEmployeeAccountQuery { EmployeeId = id });

            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// Çalışanın kullanıcı hesabı bilgilerini (e-posta ve/veya şifre) günceller.
        /// </summary>
        [HttpPut("{id:guid}/account")]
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
        [HttpDelete("{id:guid}/account")]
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

        /// <summary>
        /// Hesap ekleme isteği gövdesi.
        /// </summary>
        public sealed class LinkEmployeeAccountRequest
        {
            public string? Email { get; init; }
            public string? Password { get; init; }
        }

        /// <summary>
        /// Hesap güncelleme isteği gövdesi.
        /// </summary>
        public sealed class UpdateEmployeeAccountRequest
        {
            public string? Email { get; init; }
            public string? Password { get; init; }
        }

        /// <summary>
        /// Çalışanın hizmet listesini eşitleme isteği. Bilinmeyen alanlar reddedilir.
        /// </summary>
        [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
        public sealed class UpdateEmployeeServicesRequest
        {
            public List<Guid> ServiceIds { get; init; } = new();
        }
    }
}
