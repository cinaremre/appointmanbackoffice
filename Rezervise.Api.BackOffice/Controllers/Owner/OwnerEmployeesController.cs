using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Features.Employees.Commands.ApproveEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.CancelTimeOff;
using Rezervise.Application.Features.Employees.Commands.CreateEmployee;
using Rezervise.Application.Features.Employees.Commands.CreateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.CreateTimeOff;
using Rezervise.Application.Features.Employees.Commands.DeleteEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.RejectEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.SetEmployeePermissions;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours;
using Rezervise.Application.Features.Employees.Commands.UpdateTimeOff;
using Rezervise.Application.Features.Employees.Queries.GetBusinessSpecialWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeSpecialWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeWorkingHours;
using Rezervise.Application.Features.Owner.Employees.Commands.ApproveMyTimeOff;
using Rezervise.Application.Features.Owner.Employees.Commands.RejectMyTimeOff;
using Rezervise.Application.Features.Owner.Employees.Queries.GetMyEmployees;
using Rezervise.Application.Features.Owner.Employees.Queries.GetMyTimeOffs;
using Rezervise.BackOffice.Api.Common;
using Rezervise.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.BackOffice.Api.Controllers.Owner
{
    /// <summary>
    /// İşletme sahibinin çalışan, yetki, çalışma saati, izin ve özel çalışma
    /// saati yönetimi. Route seviyesinde BusinessOwner rolüne sınırlıdır;
    /// işletme kapsamı handler'larda doğrulanır.
    /// </summary>
    [ApiController]
    [Authorize(Roles = "BusinessOwner")]
    [Route("api/v1/owner")]
    public class OwnerEmployeesController : BackOfficeControllerBase
    {
        private readonly IMediator _mediator;

        public OwnerEmployeesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        // ===== ÇALIŞANLAR =====

        /// <summary>Sahibin çalışan listesi (yetki bayraklarıyla).</summary>
        [HttpGet("businesses/{businessId:guid}/employees")]
        public async Task<IActionResult> GetMyEmployees(
            Guid businessId,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyEmployeesQuery
            {
                BusinessId = businessId,
                Page = page ?? 1,
                PageSize = pageSize ?? 50
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkList(result.Value!.Items, result.Value.Page, result.Value.PageSize, result.Value.TotalCount);
        }

        /// <summary>Yeni çalışan oluşturur. Yalnızca işletme sahibi.</summary>
        [HttpPost("businesses/{businessId:guid}/employees")]
        public async Task<IActionResult> CreateEmployee(
            Guid businessId,
            [FromBody] CreateEmployeeCommand body,
            CancellationToken cancellationToken)
        {
            body.BusinessId = businessId;

            var result = await _mediator.Send(body, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>
        /// Çalışanın self-servis yetkilerini günceller. Yalnızca işletme sahibi.
        /// </summary>
        [HttpPut("businesses/{businessId:guid}/employees/{employeeId:guid}/permissions")]
        public async Task<IActionResult> SetEmployeePermissions(
            Guid businessId,
            Guid employeeId,
            [FromBody] OwnerEmployeePermissionsRequest body,
            CancellationToken cancellationToken)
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
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        // ===== HAFTALIK ÇALIŞMA SAATLERİ =====

        /// <summary>Çalışanın haftalık çalışma saatlerini getirir.</summary>
        [HttpGet("businesses/{businessId:guid}/employees/{employeeId:guid}/working-hours")]
        public async Task<IActionResult> GetEmployeeWorkingHours(
            Guid businessId,
            Guid employeeId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetEmployeeWorkingHoursQuery
            {
                EmployeeId = employeeId,
                BusinessId = businessId
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Çalışanın haftalık çalışma saatlerini topluca günceller.</summary>
        [HttpPut("businesses/{businessId:guid}/employees/{employeeId:guid}/working-hours")]
        public async Task<IActionResult> UpdateEmployeeWorkingHours(
            Guid businessId,
            Guid employeeId,
            [FromBody] List<EmployeeWorkingHourInput> body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new UpdateEmployeeWorkingHoursCommand
            {
                EmployeeId = employeeId,
                BusinessId = businessId,
                WorkingHours = body ?? new List<EmployeeWorkingHourInput>()
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        // ===== ÖZEL ÇALIŞMA SAATLERİ =====

        /// <summary>
        /// İşletmenin tüm çalışanlarının tarihe özel çalışma saatleri.
        /// Backoffice takvim görünümü içindir; onay bekleyenler dahildir.
        /// </summary>
        [HttpGet("businesses/{businessId:guid}/special-working-hours")]
        public async Task<IActionResult> GetBusinessSpecialWorkingHours(
            Guid businessId,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetBusinessSpecialWorkingHoursQuery
            {
                BusinessId = businessId,
                StartDate = startDate,
                EndDate = endDate
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Çalışanın tarihe özel çalışma saatlerini listeler.</summary>
        [HttpGet("businesses/{businessId:guid}/employees/{employeeId:guid}/special-working-hours")]
        public async Task<IActionResult> GetEmployeeSpecialWorkingHours(
            Guid businessId,
            Guid employeeId,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetEmployeeSpecialWorkingHoursQuery
            {
                EmployeeId = employeeId,
                BusinessId = businessId,
                StartDate = startDate,
                EndDate = endDate
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Tarihe özel çalışma saati ekler; sahibin kaydı onaylıdır.</summary>
        [HttpPost("businesses/{businessId:guid}/employees/{employeeId:guid}/special-working-hours")]
        public async Task<IActionResult> CreateSpecialWorkingHour(
            Guid businessId,
            Guid employeeId,
            [FromBody] EmployeeSpecialWorkingHourInput body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CreateEmployeeSpecialWorkingHourCommand
            {
                EmployeeId = employeeId,
                BusinessId = businessId,
                Date = body.Date,
                StartTime = body.StartTime,
                EndTime = body.EndTime,
                BreakStartTime = body.BreakStartTime,
                BreakEndTime = body.BreakEndTime,
                IsClosed = body.IsClosed
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Tarihe özel çalışma saatini günceller.</summary>
        [HttpPut("businesses/{businessId:guid}/employees/{employeeId:guid}/special-working-hours/{specialWorkingHourId:guid}")]
        public async Task<IActionResult> UpdateSpecialWorkingHour(
            Guid businessId,
            Guid employeeId,
            Guid specialWorkingHourId,
            [FromBody] EmployeeSpecialWorkingHourInput body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new UpdateEmployeeSpecialWorkingHourCommand
            {
                EmployeeId = employeeId,
                SpecialWorkingHourId = specialWorkingHourId,
                BusinessId = businessId,
                Date = body.Date,
                StartTime = body.StartTime,
                EndTime = body.EndTime,
                BreakStartTime = body.BreakStartTime,
                BreakEndTime = body.BreakEndTime,
                IsClosed = body.IsClosed
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Tarihe özel çalışma saatini siler.</summary>
        [HttpDelete("businesses/{businessId:guid}/employees/{employeeId:guid}/special-working-hours/{specialWorkingHourId:guid}")]
        public async Task<IActionResult> DeleteSpecialWorkingHour(
            Guid businessId,
            Guid employeeId,
            Guid specialWorkingHourId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeleteEmployeeSpecialWorkingHourCommand
            {
                EmployeeId = employeeId,
                SpecialWorkingHourId = specialWorkingHourId,
                BusinessId = businessId
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Çalışanın onay bekleyen özel çalışma saatini onaylar.</summary>
        [HttpPost("businesses/{businessId:guid}/employees/{employeeId:guid}/special-working-hours/{specialWorkingHourId:guid}/approve")]
        public async Task<IActionResult> ApproveSpecialWorkingHour(
            Guid businessId,
            Guid employeeId,
            Guid specialWorkingHourId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ApproveEmployeeSpecialWorkingHourCommand
            {
                SpecialWorkingHourId = specialWorkingHourId,
                EmployeeId = employeeId,
                BusinessId = businessId
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>Çalışanın özel çalışma saatini reddeder (soft delete).</summary>
        [HttpPost("businesses/{businessId:guid}/employees/{employeeId:guid}/special-working-hours/{specialWorkingHourId:guid}/reject")]
        public async Task<IActionResult> RejectSpecialWorkingHour(
            Guid businessId,
            Guid employeeId,
            Guid specialWorkingHourId,
            [FromBody] OwnerTimeOffDecisionRequest? body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new RejectEmployeeSpecialWorkingHourCommand
            {
                SpecialWorkingHourId = specialWorkingHourId,
                EmployeeId = employeeId,
                BusinessId = businessId,
                Reason = body?.Reason
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        // ===== İZİNLER =====

        /// <summary>
        /// Sahibin çalışanlarının izinleri; durum filtresiyle
        /// (0=Pending, 1=Approved, 2=Rejected, 3=Cancelled).
        /// </summary>
        [HttpGet("businesses/{businessId:guid}/time-offs")]
        public async Task<IActionResult> GetMyTimeOffs(
            Guid businessId,
            [FromQuery] OwnerTimeOffStatus? status,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyTimeOffsQuery
            {
                BusinessId = businessId,
                Status = status,
                Page = page ?? 1,
                PageSize = pageSize ?? 50
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkList(result.Value!.Items, result.Value.Page, result.Value.PageSize, result.Value.TotalCount);
        }

        /// <summary>
        /// Çalışana izin ekler. Sahibin oluşturduğu izin doğrudan onaylıdır.
        /// </summary>
        [HttpPost("businesses/{businessId:guid}/employees/{employeeId:guid}/time-offs")]
        public async Task<IActionResult> CreateTimeOff(
            Guid businessId,
            Guid employeeId,
            [FromBody] OwnerTimeOffRequest body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CreateTimeOffCommand
            {
                EmployeeId = employeeId,
                BusinessId = businessId,
                StartDate = body.StartDate,
                EndDate = body.EndDate,
                IsFullDay = body.IsFullDay,
                Type = body.Type,
                Reason = body.Reason
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>
        /// İzni düzenler. Sahip düzenlemesi onaylı kalır; çalışan düzenlemesi
        /// yeniden onaya düşer.
        /// </summary>
        [HttpPut("businesses/{businessId:guid}/employees/{employeeId:guid}/time-offs/{timeOffId:guid}")]
        public async Task<IActionResult> UpdateTimeOff(
            Guid businessId,
            Guid employeeId,
            Guid timeOffId,
            [FromBody] OwnerTimeOffRequest body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new UpdateTimeOffCommand
            {
                EmployeeId = employeeId,
                TimeOffId = timeOffId,
                BusinessId = businessId,
                StartDate = body.StartDate,
                EndDate = body.EndDate,
                IsFullDay = body.IsFullDay,
                Type = body.Type,
                Reason = body.Reason
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>İzni iptal eder (soft delete).</summary>
        [HttpPost("businesses/{businessId:guid}/employees/{employeeId:guid}/time-offs/{timeOffId:guid}/cancel")]
        public async Task<IActionResult> CancelTimeOff(
            Guid businessId,
            Guid employeeId,
            Guid timeOffId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelTimeOffCommand
            {
                EmployeeId = employeeId,
                TimeOffId = timeOffId,
                BusinessId = businessId
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>İzni onaylar; randevu çakışma kuralları domain'de yürür.</summary>
        [HttpPost("businesses/{businessId:guid}/time-offs/{timeOffId:guid}/approve")]
        public async Task<IActionResult> ApproveMyTimeOff(
            Guid businessId,
            Guid timeOffId,
            [FromBody] OwnerTimeOffDecisionRequest? body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ApproveMyTimeOffCommand
            {
                BusinessId = businessId,
                TimeOffId = timeOffId,
                Reason = body?.Reason
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>İzni reddeder (soft delete); domain akışı tek kaynaktan yürür.</summary>
        [HttpPost("businesses/{businessId:guid}/time-offs/{timeOffId:guid}/reject")]
        public async Task<IActionResult> RejectMyTimeOff(
            Guid businessId,
            Guid timeOffId,
            [FromBody] OwnerTimeOffDecisionRequest? body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new RejectMyTimeOffCommand
            {
                BusinessId = businessId,
                TimeOffId = timeOffId,
                Reason = body?.Reason
            }, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        // ===== İSTEK GÖVDELERİ =====

        /// <summary>Onay/ret istek gövdesi. Reason opsiyoneldir.</summary>
        public sealed class OwnerTimeOffDecisionRequest
        {
            /// <summary>Opsiyonel işlem gerekçesi; denetim kaydına yazılır.</summary>
            public string? Reason { get; init; }
        }

        /// <summary>Çalışan yetkileri istek gövdesi.</summary>
        public sealed class OwnerEmployeePermissionsRequest
        {
            // Tum alanlar nullable: null birakilan alan mevcut degeri korur.
            // Boylece eski istemciler yalnizca bildikleri alanlari gondererek
            // diger yetkileri yanlislikla sifirlamaz.

            public bool? CanListEmployees { get; init; }

            public bool? CanManageOwnWorkingHours { get; init; }

            public bool? CanManageOwnTimeOffs { get; init; }

            public bool? CanManageOwnSpecialWorkingHours { get; init; }

            public bool? SpecialWorkingHourApprovalRequired { get; init; }

            // Asagidaki alanlar null birakilirsa mevcut deger korunur; boylece
            // eski istemciler gonderim yapmadan uyumlu kalir.

            /// <summary>İşletmeye yeni çalışan ekleme yetkisi.</summary>
            public bool? CanCreateEmployee { get; init; }

            /// <summary>Çalışan için giriş hesabı oluşturma yetkisi.</summary>
            public bool? CanCreateEmployeeAccount { get; init; }

            /// <summary>Tüm çalışanların çalışma saatlerini düzenleme yetkisi.</summary>
            public bool? CanEditAllWorkingHours { get; init; }

            /// <summary>Başka çalışan adına izin oluşturma yetkisi.</summary>
            public bool? CanAddLeaveForOthers { get; init; }

            /// <summary>Başka çalışanın izinlerini düzenleme yetkisi.</summary>
            public bool? CanEditOthersLeaves { get; init; }

            /// <summary>Kendi izinlerini düzenleme yetkisi.</summary>
            public bool? CanEditOwnLeaves { get; init; }

            /// <summary>Başka çalışanın özel çalışma saatlerini düzenleme yetkisi.</summary>
            public bool? CanEditOthersSpecialHours { get; init; }

            /// <summary>Çalışan kendi iznini oluştururken/düzenlerken onay gereksin.</summary>
            public bool? RequireApprovalForOwnLeave { get; init; }

            public string? Reason { get; init; }
        }

        /// <summary>İzin oluşturma/düzenleme istek gövdesi.</summary>
        public sealed class OwnerTimeOffRequest
        {
            public DateTime StartDate { get; init; }

            public DateTime EndDate { get; init; }

            public bool IsFullDay { get; init; }

            public EnumTimeOffType Type { get; init; }

            public string? Reason { get; init; }
        }
    }
}
