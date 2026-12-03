using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.DTOs
{
    /// <summary>
    /// Çalışan izin kaydı.
    /// </summary>
    public class EmployeeTimeOffDto
    {
        public Guid Id { get; set; }
        public Guid EmployeeId { get; set; }
        public Guid BusinessId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsFullDay { get; set; }
        public EnumTimeOffType Type { get; set; }
        public string? Reason { get; set; }
        public EnumTimeOffStatus Status { get; set; }
        public Guid CreatedByUserId { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
