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

        /// <summary>Özel gün için mola başlangıcı (opsiyonel).</summary>
        public TimeSpan? BreakStartTime { get; private set; }

        /// <summary>Özel gün için mola bitişi (opsiyonel).</summary>
        public TimeSpan? BreakEndTime { get; private set; }

        public bool IsClosed { get; private set; }

        private EmployeeSpecialWorkingHour() { }

        public EmployeeSpecialWorkingHour(
            Guid employeeId,
            DateTime date,
            TimeSpan startTime,
            TimeSpan endTime,
            TimeSpan? breakStartTime = null,
            TimeSpan? breakEndTime = null)
            : this(Guid.NewGuid(), employeeId, date, startTime, endTime, breakStartTime, breakEndTime)
        {
        }

        public EmployeeSpecialWorkingHour(
            Guid id,
            Guid employeeId,
            DateTime date,
            TimeSpan startTime,
            TimeSpan endTime,
            TimeSpan? breakStartTime = null,
            TimeSpan? breakEndTime = null)
            : base(id)
        {
            if (employeeId == Guid.Empty)
                throw new ArgumentException("Çalışan ID boş olamaz.", nameof(employeeId));

            EmployeeId = employeeId;
            Date = date.Date;
            IsClosed = false;

            SetWorkingHours(startTime, endTime);
            SetBreakTime(breakStartTime, breakEndTime);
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
            Update(date, startTime, endTime, isClosed, null, null);
        }

        /// <summary>
        /// Tarih, saat aralığı, kapalılık ve mola bilgisini tek çağrıda günceller.
        /// Kapalı günlerde saat aralığı ve mola yok sayılır.
        /// </summary>
        public void Update(
            DateTime date,
            TimeSpan startTime,
            TimeSpan endTime,
            bool isClosed,
            TimeSpan? breakStartTime,
            TimeSpan? breakEndTime)
        {
            SetDate(date);

            if (isClosed)
            {
                BreakStartTime = null;
                BreakEndTime = null;
                Close();
                return;
            }

            SetWorkingHours(startTime, endTime);
            SetBreakTime(breakStartTime, breakEndTime);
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

        /// <summary>
        /// Özel gün molasını ayarlar. Mola, özel çalışma saatleri içinde
        /// kalmalıdır; iki değerden biri null ise mola kaldırılır.
        /// </summary>
        public void SetBreakTime(TimeSpan? breakStart, TimeSpan? breakEnd)
        {
            if (breakStart.HasValue && breakEnd.HasValue)
            {
                if (breakStart.Value >= breakEnd.Value)
                    throw new DomainException("Mola başlangıcı mola bitişinden önce olmalıdır.");

                if (breakStart.Value < StartTime || breakEnd.Value > EndTime)
                    throw new DomainException("Mola, çalışma saatleri içinde olmalıdır.");
            }

            BreakStartTime = breakStart;
            BreakEndTime = breakEnd;
            UpdatedAt = DateTime.UtcNow;
        }

        public bool IsWithinWorkingHours(DateTime dateTime)
        {
            if (IsClosed)
                return false;

            var timeOfDay = dateTime.TimeOfDay;
            return timeOfDay >= StartTime && timeOfDay < EndTime;
        }

        public bool IsWithinWorkingHours(DateTime start, DateTime end)
        {
            if (IsClosed || start >= end)
                return false;

            if (start.TimeOfDay < StartTime)
                return false;

            if (EndTime >= TimeSpan.FromHours(24))
            {
                if (start.Date == end.Date)
                    return true;

                return end == start.Date.AddDays(1) && end.TimeOfDay == TimeSpan.Zero;
            }

            return start.Date == end.Date && end.TimeOfDay <= EndTime;
        }

        public bool OverlapsBreak(DateTime start, DateTime end)
        {
            if (!BreakStartTime.HasValue || !BreakEndTime.HasValue || start >= end)
                return false;

            var isMidnightEnd = end == start.Date.AddDays(1) && end.TimeOfDay == TimeSpan.Zero;
            if (start.Date != end.Date && !isMidnightEnd)
                return false;

            return start.TimeOfDay < BreakEndTime.Value &&
                   (end.TimeOfDay > BreakStartTime.Value || isMidnightEnd);
        }
    }
}
