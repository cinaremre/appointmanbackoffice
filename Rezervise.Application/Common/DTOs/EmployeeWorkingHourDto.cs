namespace Rezervise.Application.Common.DTOs
{
    /// <summary>
    /// Çalışana özel çalışma saati (mola bilgisi dahil).
    /// </summary>
    public class EmployeeWorkingHourDto
    {
        public Guid Id { get; set; }
        public Guid EmployeeId { get; set; }
        public DayOfWeek DayOfWeek { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public TimeSpan? BreakStartTime { get; set; }
        public TimeSpan? BreakEndTime { get; set; }
        public bool IsClosed { get; set; }
        public string DayName { get; set; } = string.Empty;
    }
}
