using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Çalışanın haftalık takvimini geçersiz kılan tarih bazlı özel çalışma
    /// saati (schedule override) veya kapalılık kaydı. Örneğin normalde
    /// 09:00-18:00 çalışan biri için 20 Aralık'ta 10:00-15:00 tanımlanabilir.
    /// O tarihte haftalık takvim yerine bu kayıt geçerlidir; kayıt yoksa
    /// normal haftalık çalışma saatleri kullanılır.
    /// </summary>
    public class EmployeeSpecialWorkingHour : BaseEntity
    {
        public Guid EmployeeId { get; private set; }
        public Employee Employee { get; private set; }

        /// <summary>Yerel takvim günü (saat bilgisi taşımaz).</summary>
        public DateTime Date { get; private set; }

        public TimeSpan StartTime { get; private set; }
        public TimeSpan EndTime { get; private set; }
        public bool IsClosed { get; private set; }

        private EmployeeSpecialWorkingHour() { }

        public EmployeeSpecialWorkingHour(Guid employeeId, DateTime date, TimeSpan startTime, TimeSpan endTime)
            : this(Guid.NewGuid(), employeeId, date, startTime, endTime)
        {
        }

        public EmployeeSpecialWorkingHour(Guid id, Guid employeeId, DateTime date, TimeSpan startTime, TimeSpan endTime)
            : base(id)
        {
            if (employeeId == Guid.Empty)
                throw new ArgumentException("Çalışan ID boş olamaz.", nameof(employeeId));

            EmployeeId = employeeId;
            Date = date.Date;
            IsClosed = false;

            SetWorkingHours(startTime, endTime);
        }

        public void SetDate(DateTime date)
        {
            Date = date.Date;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Tarih, saat aralığı ve kapalılık bilgisini tek çağrıda günceller.
        /// Kapalı günlerde saat aralığı yok sayılır.
        /// </summary>
        public void Update(DateTime date, TimeSpan startTime, TimeSpan endTime, bool isClosed)
        {
            SetDate(date);

            if (isClosed)
            {
                Close();
                return;
            }

            SetWorkingHours(startTime, endTime);
            Open();
        }

        public void SetWorkingHours(TimeSpan startTime, TimeSpan endTime)
        {
            if (startTime >= endTime)
                throw new DomainException("Başlangıç saati bitiş saatinden önce olmalıdır.");

            if (startTime.TotalHours < 0 || endTime.TotalHours > 24)
                throw new DomainException("Saatler 00:00-24:00 arasında olmalıdır.");

            StartTime = startTime;
            EndTime = endTime;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Close()
        {
            IsClosed = true;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Open()
        {
            IsClosed = false;
            UpdatedAt = DateTime.UtcNow;
        }

        public bool IsWithinWorkingHours(DateTime dateTime)
        {
            if (IsClosed)
                return false;

            var timeOfDay = dateTime.TimeOfDay;
            return timeOfDay >= StartTime && timeOfDay < EndTime;
        }
    }
}
