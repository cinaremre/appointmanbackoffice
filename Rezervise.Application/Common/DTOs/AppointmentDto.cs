namespace Rezervise.Application.Common.DTOs
{
    public class AppointmentDto
    {
        public Guid Id { get; set; }
        public Guid? UserId { get; set; }
        public Guid BusinessId { get; set; }
        public Guid ServiceId { get; set; }
        public Guid EmployeeId { get; set; }
        public decimal? ServicePrice { get; set; }
        public decimal? DiscountAmount { get; set; }
        public decimal? FinalPrice { get; set; }
        public string? Currency { get; set; }
        public Guid? PriceRuleId { get; set; }
        public Guid? SeriesId { get; set; }
        public Guid[] ResourceIds { get; set; } = Array.Empty<Guid>();
        public int GroupSize { get; set; } = 1;
        public DateTime AppointmentDate { get; set; }
        public DateTime? EndTime { get; set; }
        public string Status { get; set; }
        public string? Notes { get; set; }
        public string? CancellationReason { get; set; }
        public DateTime? CancelledAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public bool IsReminderSent { get; set; }
        public DateTime? ReminderSentAt { get; set; }
        public DateTime CreatedAt { get; set; }

        // Navigation property bilgileri
        public string? UserFullName { get; set; }
        public string? UserEmail { get; set; }

        /// <summary>
        /// Müşterinin iletişim numarası. Kayıtlı kullanıcıda hesabın numarası,
        /// misafir randevuda işletmenin girdiği numara döner.
        /// </summary>
        public string? UserPhoneNumber { get; set; }
        public string? BusinessName { get; set; }
        public string? ServiceName { get; set; }
        public string? EmployeeFullName { get; set; }
        public string? EmployeeTitle { get; set; }
    }
}