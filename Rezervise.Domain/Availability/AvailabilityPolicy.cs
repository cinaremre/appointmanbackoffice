using Rezervise.Domain.Entities;

namespace Rezervise.Domain.Availability
{
    /// <summary>
    /// Bir gün için geçerli olan efektif çalışma aralığı. Null dönmesi
    /// günün tamamen kapalı olduğu anlamına gelir.
    /// </summary>
    public sealed class EffectiveWorkingDay
    {
        public EffectiveWorkingDay(
            TimeSpan startTime,
            TimeSpan endTime,
            TimeSpan? breakStartTime,
            TimeSpan? breakEndTime,
            AvailabilitySource source)
        {
            StartTime = startTime;
            EndTime = endTime;
            BreakStartTime = breakStartTime;
            BreakEndTime = breakEndTime;
            Source = source;
        }

        public TimeSpan StartTime { get; }
        public TimeSpan EndTime { get; }
        public TimeSpan? BreakStartTime { get; }
        public TimeSpan? BreakEndTime { get; }
        public AvailabilitySource Source { get; }

        /// <summary>
        /// Yerel zaman aralığının tamamının bu çalışma aralığında ve mola
        /// dışında kaldığını kontrol eder.
        /// </summary>
        public bool Covers(DateTime localStart, DateTime localEnd)
        {
            if (localStart >= localEnd)
                return false;

            var dayDate = localStart.Date;
            var windowStart = dayDate.Add(StartTime);
            var windowEnd = dayDate.Add(EndTime);

            if (localStart < windowStart || localEnd > windowEnd)
                return false;

            if (BreakStartTime.HasValue && BreakEndTime.HasValue)
            {
                var breakStart = dayDate.Add(BreakStartTime.Value);
                var breakEnd = dayDate.Add(BreakEndTime.Value);

                if (localStart < breakEnd && localEnd > breakStart)
                    return false;
            }

            return true;
        }
    }

    public enum AvailabilitySource
    {
        BusinessWeekly = 0,
        EmployeeWeekly = 1,
        EmployeeOverride = 2
    }

    /// <summary>
    /// Müsaitlik hesabının tek kaynağı. Sıra:
    /// işletme haftalık kapalı günü → tarihe özel çalışma saati →
    /// çalışanın haftalık saati → işletme haftalık saati.
    /// İzin, mola, tampon ve randevu çakışmaları çağıran tarafından ayrıca
    /// uygulanır; bu politika yalnızca efektif takvimi çözer.
    /// </summary>
    public static class AvailabilityPolicy
    {
        public static EffectiveWorkingDay? ResolveEffectiveDay(
            Business business,
            Employee employee,
            EmployeeSpecialWorkingHour? overrideHour,
            DateTime localDate)
        {
            var businessWeekly = business.GetWorkingHourByDay(localDate.DayOfWeek);

            // İşletmenin haftalık kapalı günü, çalışanın kendi mesaisi olsa
            // bile işletmeyi kapatır. Boş kayıt "kapalı" sayılmaz; bu durumda
            // çalışanın kendi mesaisi veya override geçerlidir.
            if (businessWeekly is not null && businessWeekly.IsClosed)
                return null;

            // Onay bekleyen çalışan kaydı müsaitliği değiştirmez; normal
            // haftalık takvim geçerli olur.
            if (overrideHour is not null && overrideHour.IsApproved)
            {
                if (overrideHour.IsClosed)
                    return null;

                return new EffectiveWorkingDay(
                    overrideHour.StartTime,
                    overrideHour.EndTime,
                    overrideHour.BreakStartTime,
                    overrideHour.BreakEndTime,
                    AvailabilitySource.EmployeeOverride);
            }

            var employeeWeekly = employee.GetWorkingHourByDay(localDate.DayOfWeek);
            if (employeeWeekly is not null)
            {
                if (employeeWeekly.IsClosed)
                    return null;

                return new EffectiveWorkingDay(
                    employeeWeekly.StartTime,
                    employeeWeekly.EndTime,
                    employeeWeekly.BreakStartTime,
                    employeeWeekly.BreakEndTime,
                    AvailabilitySource.EmployeeWeekly);
            }

            if (businessWeekly is null)
                return null;

            return new EffectiveWorkingDay(
                businessWeekly.StartTime,
                businessWeekly.EndTime,
                null,
                null,
                AvailabilitySource.BusinessWeekly);
        }

        /// <summary>
        /// Randevular arası tampon süre dahil çakışma kontrolü. Aday aralığın
        /// da bitişine tampon eklenir; böylece iki randevu arasında her iki
        /// yönde de en az tampon kadar boşluk kalır.
        /// </summary>
        public static bool HasAppointmentConflict(
            IEnumerable<Appointment> appointments,
            DateTime candidateStartUtc,
            DateTime candidateEndUtc,
            int bufferMinutes,
            int fallbackDurationMinutes)
        {
            var buffer = Math.Max(0, bufferMinutes);
            var candidateEndWithBuffer = candidateEndUtc.AddMinutes(buffer);

            foreach (var appointment in appointments)
            {
                var existingEnd = (appointment.EndTime ??
                    appointment.AppointmentDate.AddMinutes(fallbackDurationMinutes))
                    .AddMinutes(buffer);

                if (appointment.AppointmentDate < candidateEndWithBuffer &&
                    existingEnd > candidateStartUtc)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
