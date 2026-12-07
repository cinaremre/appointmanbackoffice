namespace Rezervise.Application.Features.Admin.Appointments.Queries.GetAdminAppointmentConflicts
{
    /// <summary>
    /// Tek bir randevu çakışması/ihlali özeti. Aynı çalışanın gerçek
    /// zaman aralığı çakışmaları tek kayıtta gruplanır; mesai, izin veya
    /// işletme kapanışı dışında kalan randevular ayrı kayıtlarda raporlanır.
    /// </summary>
    public class AdminAppointmentConflictDto
    {
        public Guid BusinessId { get; set; }

        /// <summary>Çakışan randevuların atandığı çalışan.</summary>
        public Guid EmployeeId { get; set; }

        /// <summary>Çakışmanın/ihlalin başlangıç saati (UTC).</summary>
        public DateTime AppointmentDate { get; set; }

        /// <summary>Çakışan aralığın bitişi (UTC).</summary>
        public DateTime EndTime { get; set; }

        /// <summary>
        /// Çakışma türü: Overlap, OutsideSchedule, OnLeave, BusinessClosed.
        /// </summary>
        public string ConflictType { get; set; } = "Overlap";

        /// <summary>Yöneticiye gösterilecek açıklama.</summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>Gruptaki aktif randevu sayısı.</summary>
        public int Count { get; set; }

        /// <summary>İlgili randevuların kimlikleri.</summary>
        public IReadOnlyList<Guid> AppointmentIds { get; set; } = Array.Empty<Guid>();
    }
}
