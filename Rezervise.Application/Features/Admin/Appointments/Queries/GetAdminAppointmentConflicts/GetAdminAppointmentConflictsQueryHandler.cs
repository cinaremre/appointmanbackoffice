using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Availability;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Appointments.Queries.GetAdminAppointmentConflicts
{
    /// <summary>
    /// Verilen işletmenin verilen günündeki randevu sorunlarını tespit eder.
    /// Üç tür bulgu döner:
    /// 1. Aynı çalışanda gerçek zaman aralığı çakışması (Overlap).
    /// 2. Randevunun çalışanın efektif mesaisi dışında kalması
    ///    (OutsideSchedule) — haftalık saat, tarihe özel saat veya işletme
    ///    haftalık kapanışı dikkate alınır.
    /// 3. Onaylı izin (OnLeave) veya işletme özel kapanışı (BusinessClosed)
    ///    ile kesişme.
    /// Mevcut randevular silinmez; yalnızca yönetici müdahalesi için raporlanır.
    /// </summary>
    public class GetAdminAppointmentConflictsQueryHandler
        : IRequestHandler<GetAdminAppointmentConflictsQuery, Result<IReadOnlyList<AdminAppointmentConflictDto>>>
    {
        private const int FallbackDurationMinutes = 30;

        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<Business>? _businessRepository;
        private readonly IRepository<Employee>? _employeeRepository;
        private readonly IRepository<EmployeeSpecialWorkingHour>? _specialHourRepository;
        private readonly IDateTimeService? _dateTimeService;

        public GetAdminAppointmentConflictsQueryHandler(
            IRepository<Appointment> appointmentRepository,
            IRepository<Business>? businessRepository = null,
            IRepository<Employee>? employeeRepository = null,
            IRepository<EmployeeSpecialWorkingHour>? specialHourRepository = null,
            IDateTimeService? dateTimeService = null)
        {
            _appointmentRepository = appointmentRepository;
            _businessRepository = businessRepository;
            _employeeRepository = employeeRepository;
            _specialHourRepository = specialHourRepository;
            _dateTimeService = dateTimeService;
        }

        public async Task<Result<IReadOnlyList<AdminAppointmentConflictDto>>> Handle(
            GetAdminAppointmentConflictsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                // 1. Gün sınırları UTC olarak hesaplanır; saat/dakika bilgisi
                //    istekten bağımsız olarak sıfırlanır.
                var dayStart = DateTime.SpecifyKind(request.Date.Date, DateTimeKind.Utc);
                var dayEnd = dayStart.AddDays(1);

                // 2. O günün aktif randevularını hizmet bilgisiyle getir.
                var activeAppointments = (await _appointmentRepository.FindWithIncludesAsync(
                        a => a.BusinessId == request.BusinessId
                            && a.AppointmentDate >= dayStart
                            && a.AppointmentDate < dayEnd
                            && (a.Status == EnumAppointmentStatus.Pending
                                || a.Status == EnumAppointmentStatus.Confirmed),
                        new[] { nameof(Appointment.Service) },
                        cancellationToken))
                    .ToList();

                var conflicts = new List<AdminAppointmentConflictDto>();

                // 3. Gerçek zaman aralığı çakışmaları: çalışan bazında sırala,
                //    kesişen randevuları tek kümede grupla.
                conflicts.AddRange(DetectOverlaps(request.BusinessId, activeAppointments));

                // 4. Mesai, izin ve işletme kapanışı ihlalleri yalnızca gerekli
                //    bağımlılıklar mevcut olduğunda hesaplanır (geriye dönük test
                //    uyumu için opsiyonel bağımlılıklar).
                if (_businessRepository is not null &&
                    _employeeRepository is not null &&
                    _dateTimeService is not null &&
                    activeAppointments.Count > 0)
                {
                    conflicts.AddRange(await DetectScheduleViolationsAsync(
                        request.BusinessId,
                        activeAppointments,
                        cancellationToken));
                }

                var ordered = conflicts
                    .OrderBy(c => c.AppointmentDate)
                    .ThenBy(c => c.EmployeeId)
                    .ThenBy(c => c.ConflictType)
                    .ToList();

                return Result.Success((IReadOnlyList<AdminAppointmentConflictDto>)ordered);
            }
            catch (Exception ex)
            {
                return Result.Failure<IReadOnlyList<AdminAppointmentConflictDto>>(
                    Error.Internal("Randevu çakışmaları getirilirken bir hata oluştu.", ex.Message));
            }
        }

        private static IEnumerable<AdminAppointmentConflictDto> DetectOverlaps(
            Guid businessId,
            IReadOnlyList<Appointment> appointments)
        {
            foreach (var group in appointments.GroupBy(a => a.EmployeeId))
            {
                var ranges = group
                    .Select(a => new
                    {
                        Appointment = a,
                        Start = a.AppointmentDate,
                        End = a.EndTime ?? a.AppointmentDate.AddMinutes(
                            a.Service?.DurationInMinutes ?? FallbackDurationMinutes)
                    })
                    .OrderBy(x => x.Start)
                    .ThenBy(x => x.End)
                    .ToList();

                var cluster = new List<Appointment>();
                DateTime clusterEnd = default;

                foreach (var item in ranges)
                {
                    if (cluster.Count == 0)
                    {
                        cluster.Add(item.Appointment);
                        clusterEnd = item.End;
                        continue;
                    }

                    // Bitişik aralıklar (end == start) çakışma sayılmaz.
                    if (item.Start < clusterEnd)
                    {
                        cluster.Add(item.Appointment);
                        if (item.End > clusterEnd)
                            clusterEnd = item.End;
                    }
                    else
                    {
                        if (cluster.Count > 1)
                            yield return BuildOverlap(businessId, group.Key, cluster);

                        cluster = new List<Appointment> { item.Appointment };
                        clusterEnd = item.End;
                    }
                }

                if (cluster.Count > 1)
                    yield return BuildOverlap(businessId, group.Key, cluster);
            }
        }

        private static AdminAppointmentConflictDto BuildOverlap(
            Guid businessId,
            Guid employeeId,
            List<Appointment> cluster)
        {
            var ordered = cluster.OrderBy(a => a.AppointmentDate).ToList();
            var start = ordered.First().AppointmentDate;
            var end = ordered.Max(a => a.EndTime ??
                a.AppointmentDate.AddMinutes(a.Service?.DurationInMinutes ?? FallbackDurationMinutes));

            return new AdminAppointmentConflictDto
            {
                BusinessId = businessId,
                EmployeeId = employeeId,
                AppointmentDate = start,
                EndTime = end,
                ConflictType = "Overlap",
                Message = $"{cluster.Count} randevu aynı zaman aralığında çakışıyor.",
                Count = cluster.Count,
                AppointmentIds = ordered.Select(a => a.Id).OrderBy(id => id).ToList()
            };
        }

        private async Task<IEnumerable<AdminAppointmentConflictDto>> DetectScheduleViolationsAsync(
            Guid businessId,
            IReadOnlyList<Appointment> appointments,
            CancellationToken cancellationToken)
        {
            var business = (await _businessRepository!.FindWithIncludesAsync(
                    b => b.Id == businessId && !b.IsDeleted,
                    new[] { nameof(Business.WorkingHours), nameof(Business.SpecialClosures) },
                    cancellationToken))
                .FirstOrDefault();

            if (business is null)
                return Enumerable.Empty<AdminAppointmentConflictDto>();

            var employeeIds = appointments.Select(a => a.EmployeeId).Distinct().ToList();

            var employees = (await _employeeRepository!.FindWithIncludesAsync(
                    e => employeeIds.Contains(e.Id) && !e.IsDeleted,
                    new[] { nameof(Employee.WorkingHours), nameof(Employee.TimeOffs) },
                    cancellationToken))
                .GroupBy(e => e.Id)
                .ToDictionary(g => g.Key, g => g.First());

            // Randevular UTC saklanır; yerel güne göre özel saat aranır.
            // UTC ±1 gün penceresi saat dilimi kaymalarını kapsar.
            var localDates = appointments
                .Select(a => _dateTimeService!.ToBusinessLocalTime(a.AppointmentDate).Date)
                .Distinct()
                .ToList();

            List<EmployeeSpecialWorkingHour> specialHours = new();
            if (_specialHourRepository is not null && localDates.Count > 0)
            {
                var minDate = localDates.Min();
                var maxDate = localDates.Max();

                specialHours = (await _specialHourRepository.FindAsync(
                        s => employeeIds.Contains(s.EmployeeId)
                             && s.Date >= minDate
                             && s.Date <= maxDate
                             && !s.IsDeleted,
                        cancellationToken))
                    .ToList();
            }

            var specialByEmployeeDate = specialHours
                .GroupBy(s => (s.EmployeeId, s.Date))
                .ToDictionary(g => g.Key, g => g.First());

            var results = new List<AdminAppointmentConflictDto>();

            foreach (var appointment in appointments)
            {
                if (!employees.TryGetValue(appointment.EmployeeId, out var employee))
                    continue;

                var duration = appointment.Service?.DurationInMinutes ?? FallbackDurationMinutes;
                var localStart = _dateTimeService!.ToBusinessLocalTime(appointment.AppointmentDate);
                var localEnd = localStart.AddMinutes(duration);

                specialByEmployeeDate.TryGetValue(
                    (appointment.EmployeeId, localStart.Date), out var specialHour);

                var effectiveDay = AvailabilityPolicy.ResolveEffectiveDay(
                    business, employee, specialHour, localStart.Date);

                if (effectiveDay is null)
                {
                    results.Add(BuildViolation(
                        businessId,
                        appointment,
                        localStart,
                        localEnd,
                        "OutsideSchedule",
                        "Randevu, çalışanın çalışmadığı bir güne düşüyor."));
                    continue;
                }

                if (!effectiveDay.Covers(localStart, localEnd))
                {
                    results.Add(BuildViolation(
                        businessId,
                        appointment,
                        localStart,
                        localEnd,
                        "OutsideSchedule",
                        "Randevu, çalışanın efektif çalışma saati veya molası dışında kalıyor."));
                }

                if (employee.IsOnApprovedTimeOff(localStart, localEnd))
                {
                    results.Add(BuildViolation(
                        businessId,
                        appointment,
                        localStart,
                        localEnd,
                        "OnLeave",
                        "Randevu, çalışanın onaylı izniyle kesişiyor."));
                }

                if (business.IsClosedBySpecialClosure(localStart, localEnd))
                {
                    results.Add(BuildViolation(
                        businessId,
                        appointment,
                        localStart,
                        localEnd,
                        "BusinessClosed",
                        "Randevu, işletmenin özel kapanışıyla kesişiyor."));
                }
            }

            return results;
        }

        private static AdminAppointmentConflictDto BuildViolation(
            Guid businessId,
            Appointment appointment,
            DateTime localStart,
            DateTime localEnd,
            string type,
            string message)
        {
            return new AdminAppointmentConflictDto
            {
                BusinessId = businessId,
                EmployeeId = appointment.EmployeeId,
                AppointmentDate = appointment.AppointmentDate,
                EndTime = appointment.AppointmentDate.Add(localEnd - localStart),
                ConflictType = type,
                Message = message,
                Count = 1,
                AppointmentIds = new[] { appointment.Id }
            };
        }
    }
}
