namespace Rezervise.Application.Common.DTOs
{
    /// <summary>
    /// İşletmenin tarih aralığı bazlı özel kapanışı. Tarihler işletmenin
    /// yerel duvar saatindedir; EndDate dahildir.
    /// </summary>
    public class BusinessSpecialClosureDto
    {
        public Guid Id { get; set; }
        public Guid BusinessId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsFullDay { get; set; }
        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }
        public string? Reason { get; set; }
    }
}
