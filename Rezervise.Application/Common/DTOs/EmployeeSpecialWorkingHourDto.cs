namespace Rezervise.Application.Common.DTOs
{
    /// <summary>
    /// Çalışanın belirli bir tarihe özel çalışma saati (özel müsaitlik).
    /// Mola bilgisi opsiyoneldir; tanımlıysa yalnızca o gün için geçerlidir.
    /// </summary>
    public class EmployeeSpecialWorkingHourDto
    {
        public Guid Id { get; set; }
        public Guid EmployeeId { get; set; }
        public DateTime Date { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public TimeSpan? BreakStartTime { get; set; }
        public TimeSpan? BreakEndTime { get; set; }
        public bool IsClosed { get; set; }
    }

    /// <summary>Özel çalışma saati girdisi.</summary>
    public class EmployeeSpecialWorkingHourInput
    {
        public DateTime Date { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public TimeSpan? BreakStartTime { get; set; }
        public TimeSpan? BreakEndTime { get; set; }
        public bool IsClosed { get; set; }
    }
}
