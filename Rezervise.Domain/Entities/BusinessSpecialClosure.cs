using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// İşletmenin haftalık takvimini geçersiz kılan tarih bazlı özel kapanış.
    /// Tam gün kapanışta o tarih aralığında hiç slot üretilmez; saatlik
    /// kapanışta yalnızca ilgili saat aralığı kapatılır. Tarihler işletmenin
    /// yerel duvar saatindedir ve bitiş tarihi dahildir.
    /// </summary>
    public class BusinessSpecialClosure : BaseEntity
    {
        public Guid BusinessId { get; private set; }
        public Business Business { get; private set; }

        /// <summary>Kapanışın başladığı yerel takvim günü.</summary>
        public DateTime StartDate { get; private set; }

        /// <summary>Kapanışın bittiği yerel takvim günü (dahil).</summary>
        public DateTime EndDate { get; private set; }

        /// <summary>Tam gün kapanış mı, saatlik kapanış mı?</summary>
        public bool IsFullDay { get; private set; }

        /// <summary>Saatlik kapanış başlangıcı; tam gün kapanışta null.</summary>
        public TimeSpan? StartTime { get; private set; }

        /// <summary>Saatlik kapanış bitişi; tam gün kapanışta null.</summary>
        public TimeSpan? EndTime { get; private set; }

        public string? Reason { get; private set; }

        private BusinessSpecialClosure() { }

        public BusinessSpecialClosure(
            Guid businessId,
            DateTime startDate,
            DateTime endDate,
            bool isFullDay,
            TimeSpan? startTime = null,
            TimeSpan? endTime = null,
            string? reason = null)
            : this(Guid.NewGuid(), businessId, startDate, endDate, isFullDay, startTime, endTime, reason)
        {
        }

        public BusinessSpecialClosure(
            Guid id,
            Guid businessId,
            DateTime startDate,
            DateTime endDate,
            bool isFullDay,
            TimeSpan? startTime = null,
            TimeSpan? endTime = null,
            string? reason = null)
            : base(id)
        {
            if (businessId == Guid.Empty)
                throw new ArgumentException("İşletme ID boş olamaz.", nameof(businessId));

            BusinessId = businessId;
            SetPeriod(startDate, endDate, isFullDay, startTime, endTime, reason);
        }

        public void Update(
            DateTime startDate,
            DateTime endDate,
            bool isFullDay,
            TimeSpan? startTime,
            TimeSpan? endTime,
            string? reason)
        {
            SetPeriod(startDate, endDate, isFullDay, startTime, endTime, reason);
        }

        private void SetPeriod(
            DateTime startDate,
            DateTime endDate,
            bool isFullDay,
            TimeSpan? startTime,
            TimeSpan? endTime,
            string? reason)
        {
            if (startDate.Date > endDate.Date)
                throw new DomainException("Kapanış başlangıç tarihi bitiş tarihinden sonra olamaz.");

            if (reason != null && reason.Length > 500)
                throw new DomainException("Kapanış gerekçesi 500 karakterden uzun olamaz.");

            if (!isFullDay)
            {
                if (!startTime.HasValue || !endTime.HasValue)
                    throw new DomainException("Saatlik kapanışta başlangıç ve bitiş saati zorunludur.");

                if (startTime.Value >= endTime.Value)
                    throw new DomainException("Kapanış başlangıç saati bitiş saatinden önce olmalıdır.");

                if (startTime.Value.TotalHours < 0 || endTime.Value.TotalHours > 24)
                    throw new DomainException("Kapanış saatleri 00:00-24:00 arasında olmalıdır.");
            }

            StartDate = startDate.Date;
            EndDate = endDate.Date;
            IsFullDay = isFullDay;
            StartTime = isFullDay ? null : startTime;
            EndTime = isFullDay ? null : endTime;
            Reason = reason;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Verilen yerel günün kapanış aralığına dahil olup olmadığını belirler.</summary>
        public bool CoversDate(DateTime date)
        {
            var day = date.Date;
            return day >= StartDate.Date && day <= EndDate.Date;
        }

        /// <summary>
        /// Verilen yerel zaman aralığının bu kapanışla kesişip kesişmediğini
        /// belirler. Tam gün kapanış kapsanan her gün için true döner.
        /// </summary>
        public bool OverlapsWith(DateTime localStart, DateTime localEnd)
        {
            if (localStart >= localEnd)
                return false;

            // Gece yarısında biten aralıkta son gün bir önceki gündür.
            var lastDay = localEnd.TimeOfDay == TimeSpan.Zero && localEnd > localStart
                ? localEnd.Date.AddDays(-1)
                : localEnd.Date;

            for (var day = localStart.Date; day <= lastDay; day = day.AddDays(1))
            {
                if (!CoversDate(day))
                    continue;

                if (IsFullDay)
                    return true;

                var closureStart = day.Add(StartTime!.Value);
                var closureEnd = day.Add(EndTime!.Value);

                if (localStart < closureEnd && localEnd > closureStart)
                    return true;
            }

            return false;
        }
    }
}
