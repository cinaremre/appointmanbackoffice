namespace Rezervise.Application.Common.DTOs
{
    /// <summary>
    /// İşletme genel çalışma saati girdisi (işletme oluşturma sırasında kullanılır).
    /// </summary>
    public class WorkingHourInput
    {
        public DayOfWeek DayOfWeek { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public bool IsClosed { get; set; }
    }

    /// <summary>
    /// Çalışana özel çalışma saati girdisi (mola bilgisi dahil).
    /// </summary>
    public class EmployeeWorkingHourInput
    {
        public DayOfWeek DayOfWeek { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public bool IsClosed { get; set; }
        public TimeSpan? BreakStartTime { get; set; }
        public TimeSpan? BreakEndTime { get; set; }
    }
}
