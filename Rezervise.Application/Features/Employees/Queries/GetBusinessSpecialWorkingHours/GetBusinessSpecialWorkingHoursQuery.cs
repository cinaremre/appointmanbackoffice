using Rezervise.Application.Common.Results;
using Rezervise.Domain.Enums;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetBusinessSpecialWorkingHours
{
    /// <summary>
    /// İşletmenin tüm çalışanlarının tarihe özel çalışma saatlerini listeler.
    /// Backoffice takvim görünümü içindir; yalnızca işletme yöneticisi.
    /// </summary>
    public class GetBusinessSpecialWorkingHoursQuery
        : IRequest<Result<List<BusinessSpecialWorkingHourDto>>>
    {
        public Guid BusinessId { get; set; }

        /// <summary>Başlangıç tarihi (dahil, opsiyonel).</summary>
        public DateTime? StartDate { get; set; }

        /// <summary>Bitiş tarihi (dahil, opsiyonel).</summary>
        public DateTime? EndDate { get; set; }
    }

    public class BusinessSpecialWorkingHourDto
    {
        public Guid Id { get; init; }
        public Guid EmployeeId { get; init; }
        public string EmployeeName { get; init; } = string.Empty;
        public DateTime Date { get; init; }
        public TimeSpan StartTime { get; init; }
        public TimeSpan EndTime { get; init; }
        public TimeSpan? BreakStartTime { get; init; }
        public TimeSpan? BreakEndTime { get; init; }
        public bool IsClosed { get; init; }
        public EnumApprovalStatus Status { get; init; }
        public string? ApprovedBy { get; init; }
    }
}
