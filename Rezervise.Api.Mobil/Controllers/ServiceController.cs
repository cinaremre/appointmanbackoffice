using System.Text.Json.Serialization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Services.Commands.ActivateService;
using Rezervise.Application.Features.Services.Commands.AssignEmployeesToService;
using Rezervise.Application.Features.Services.Commands.CreateService;
using Rezervise.Application.Features.Services.Commands.DeactivateService;
using Rezervise.Application.Features.Services.Commands.RemoveEmployeeFromService;
using Rezervise.Application.Features.Services.Commands.UpdateService;
using Rezervise.Application.Features.Services.Queries.GetServiceById;
using Rezervise.Application.Features.Services.Queries.GetServiceEmployees;
using Rezervise.Application.Features.Services.Queries.GetServicesByBusiness;
using Rezervise.Application.Features.Services.Queries.SearchServices;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.Api.Controllers
{
    /// <summary>
    /// İşletme hizmetleri ile ilgili işlemleri yönetir.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ServiceController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ICurrentUserService _currentUser;

        public ServiceController(IMediator mediator, ICurrentUserService currentUser)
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
        /// Yeni hizmet oluşturur.
        /// </summary>
        /// <param name="command">Hizmet bilgileri</param>
        /// <returns>Oluşturulan hizmetin ID'si</returns>
        [HttpPost]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Create([FromBody] CreateServiceCommand command)
        {
            // 1. OwnerId JWT'den gelir; gövde değerine güvenilmez.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.OwnerId = userId;

            // 2. Command'i mediator ile gönder
            var result = await _mediator.Send(command);

            // 2. Sonuça göre cevap döndür
            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Hizmet bilgilerini günceller.
        /// </summary>
        /// <param name="command">Güncelleme bilgileri</param>
        /// <returns>Güncellenen hizmetin ID'si</returns>
        [HttpPut]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Update([FromBody] UpdateServiceCommand command)
        {
            // 1. OwnerId JWT'den gelir; gövde değerine güvenilmez.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.OwnerId = userId;

            // 2. Command'i mediator ile gönder
            var result = await _mediator.Send(command);

            // 2. Sonuça göre cevap döndür
            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Hizmeti aktif eder.
        /// </summary>
        /// <param name="id">Hizmet ID'si</param>
        /// <param name="command">Aktivasyon bilgileri</param>
        /// <returns>Aktif edilen hizmetin ID'si</returns>
        [HttpPost("{id}/activate")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Activate(Guid id, [FromBody] ActivateServiceCommand command)
        {
            // 1. ID ve sahip kimliği güvenilir kaynaklardan alınır.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.ServiceId = id;
            command.OwnerId = userId;
            command.ActivatedBy = userId.ToString();

            // 2. Mediator ile gönder
            var result = await _mediator.Send(command);

            // 3. Sonuça göre cevap döndür
            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Hizmeti pasif eder.
        /// </summary>
        /// <param name="id">Hizmet ID'si</param>
        /// <param name="command">Deaktivasyon bilgileri</param>
        /// <returns>Pasif edilen hizmetin ID'si</returns>
        [HttpPost("{id}/deactivate")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Deactivate(Guid id, [FromBody] DeactivateServiceCommand command)
        {
            // 1. ID ve sahip kimliği güvenilir kaynaklardan alınır.
            if (ResolveCurrentUserId(out var userId) is { } unauthorized)
                return unauthorized;

            command.ServiceId = id;
            command.OwnerId = userId;
            command.DeactivatedBy = userId.ToString();

            // 2. Mediator ile gönder
            var result = await _mediator.Send(command);

            // 3. Sonuça göre cevap döndür
            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// ID'ye göre hizmet getirir.
        /// </summary>
        /// <param name="id">Hizmet ID'si</param>
        /// <returns>Hizmet detayı</returns>
        [HttpGet("{id}")]
        [ProducesResponseType(typeof(Result<ServiceDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<ServiceDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(Guid id)
        {
            // 1. Query'yi oluştur
            var query = new GetServiceByIdQuery { ServiceId = id };

            // 2. Mediator ile gönder
            var result = await _mediator.Send(query);

            // 3. Sonuça göre cevap döndür
            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// İşletmeye göre hizmetleri getirir.
        /// </summary>
        /// <param name="businessId">İşletme ID'si</param>
        /// <param name="isActive">Sadece aktif hizmetler mi? (opsiyonel)</param>
        /// <param name="pageNumber">Sayfa numarası (varsayılan: 1)</param>
        /// <param name="pageSize">Sayfa boyutu (varsayılan: 10)</param>
        /// <returns>Hizmet listesi</returns>
        [HttpGet("business/{businessId}")]
        [ProducesResponseType(typeof(Result<List<ServiceDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<ServiceDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetByBusiness(
            Guid businessId,
            [FromQuery] bool? isActive = null,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 10)
        {
            // 1. Query'yi oluştur
            var query = new GetServicesByBusinessQuery
            {
                BusinessId = businessId,
                IsActive = isActive,
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            // 2. Mediator ile gönder
            var result = await _mediator.Send(query);

            // 3. Sonuça göre cevap döndür
            if (result.IsSuccess)
                return Ok(result);

            return NotFound(result);
        }

        /// <summary>
        /// Hizmete bağlı çalışanları getirir.
        /// </summary>
        /// <param name="serviceId">Hizmet ID'si</param>
        [HttpGet("{serviceId:guid}/employees")]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(Result<List<EmployeeDto>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetEmployees(Guid serviceId)
        {
            var result = await _mediator.Send(new GetServiceEmployeesQuery
            {
                ServiceId = serviceId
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
        /// Hizmete bir veya birden fazla çalışan bağlar. Zaten bağlı olan
        /// çiftler için ikinci kayıt yazılmaz.
        /// </summary>
        /// <param name="serviceId">Hizmet ID'si</param>
        /// <param name="body">Bağlanacak çalışan ID'leri</param>
        [HttpPost("{serviceId:guid}/employees")]
        [ProducesResponseType(typeof(Result<List<Guid>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<Guid>>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<List<Guid>>), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(Result<List<Guid>>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> AssignEmployees(
            Guid serviceId,
            [FromBody] AssignServiceEmployeesRequest body)
        {
            var result = await _mediator.Send(new AssignEmployeesToServiceCommand
            {
                ServiceId = serviceId,
                EmployeeIds = body.EmployeeIds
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
        /// Hizmet ile çalışan arasındaki tek bağı kaldırır. Çalışan ve hizmet
        /// kayıtları silinmez.
        /// </summary>
        /// <param name="serviceId">Hizmet ID'si</param>
        /// <param name="employeeId">Çalışan ID'si</param>
        [HttpDelete("{serviceId:guid}/employees/{employeeId:guid}")]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(Result<Guid>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> RemoveEmployee(Guid serviceId, Guid employeeId)
        {
            var result = await _mediator.Send(new RemoveEmployeeFromServiceCommand
            {
                ServiceId = serviceId,
                EmployeeId = employeeId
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
        /// Hizmet araması. İşletme, kategori veya arama terimine göre filtrelenebilir.
        /// </summary>
        [HttpGet("search")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(Result<List<ServiceDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<List<ServiceDto>>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Search(
     [FromQuery] Guid? businessId = null,
     [FromQuery] Guid? serviceCategoryId = null,
     [FromQuery] bool? isActive = null,
     [FromQuery] string? searchTerm = null,
     [FromQuery] int pageNumber = 1,
     [FromQuery] int pageSize = 20)
        {
            var query = new SearchServicesQuery
            {
                BusinessId = businessId,
                ServiceCategoryId = serviceCategoryId,
                IsActive = isActive,
                SearchTerm = searchTerm,
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            var result = await _mediator.Send(query);

            if (result.IsSuccess)
                return Ok(result);

            return BadRequest(result);
        }

        /// <summary>
        /// Hizmete çalışan bağlama isteği. Bilinmeyen alanlar reddedilir.
        /// </summary>
        [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
        public sealed class AssignServiceEmployeesRequest
        {
            public List<Guid> EmployeeIds { get; init; } = new();
        }
    }
}