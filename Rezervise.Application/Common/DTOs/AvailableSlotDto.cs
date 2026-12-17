namespace Rezervise.Application.Common.DTOs
{
    public class AvailableSlotDto
    {
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public decimal? ListPrice { get; set; }
        public decimal? DiscountAmount { get; set; }
        public decimal? FinalPrice { get; set; }
        public string? Currency { get; set; }
        public int RemainingCapacity { get; set; }
        public bool IsAvailable { get; set; }
    }
}