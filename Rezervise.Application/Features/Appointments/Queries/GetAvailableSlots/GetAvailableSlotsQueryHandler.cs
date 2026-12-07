using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Availability;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Appointments.Queries.GetAvailableSlots
{
    public class GetAvailableSlotsQueryHandler : IRequestHandler<GetAvailableSlotsQuery, Result<List<AvailableSlotDto>>>
    {
        private const int SlotStepMinutes = 15;

        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Service> _serviceRepository;
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<EmployeeSpecialWorkingHour> _specialHourRepository;
        private readonly IDateTimeService _dateTimeService;

        public GetAvailableSlotsQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<Employee> employeeRepository,
            IRepository<Service> serviceRepository,
            IRepository<Appointment> appointmentRepository,
            IRepository<EmployeeSpecialWorkingHour> specialHourRepository,
            IDateTimeService dateTimeService)
        {
            _businessRepository = businessRepository;
            _employeeRepository = employeeRepository;
            _serviceRepository = serviceRepository;
            _appointmentRepository = appointmentRepository;
            _specialHourRepository = specialHourRepository;
            _dateTimeService = dateTimeService;
        }

        public async Task<Result<List<AvailableSlotDto>>> Handle(GetAvailableSlotsQuery request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. İşletme kontrolü.
                //    WorkingHours ve SpecialClosures yüklenmezse müsaitlik yanlış hesaplanır.
                var businesses = await _businessRepository.FindWithIncludesAsync(
                    b => b.Id == request.BusinessId && !b.IsDeleted,
                    new[] { nameof(Business.WorkingHours), nameof(Business.SpecialClosures) },
                    cancellationToken);

                var business = businesses.FirstOrDefault();
                if (business is null)
                    return Result<List<AvailableSlotDto>>.Failure(Error.NotFound("İşletme", request.BusinessId.ToString()));

                if (!business.IsActive)
                    return Result<List<AvailableSlotDto>>.Failure(Error.BusinessRule("İşletme aktif değil."));

                // 2. Çalışan kontrolü.
                //    Navigasyonlar yüklenmezse domain kontrolleri sessizce yanlış sonuç verir.
                var employees = await _employeeRepository.FindWithIncludesAsync(
                    e => e.Id == request.EmployeeId && !e.IsDeleted,
                    new[]
                    {
                        nameof(Employee.EmployeeServices),  // CanProvideService
                        nameof(Employee.WorkingHours),      // haftalık takvim
                        nameof(Employee.TimeOffs)           // izin
                    },
                    cancellationToken);

                var employee = employees.FirstOrDefault();
                if (employee is null)
                    return Result<List<AvailableSlotDto>>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                if (!employee.IsActive)
                    return Result<List<AvailableSlotDto>>.Failure(Error.BusinessRule("Çalışan aktif değil."));

                if (employee.BusinessId != request.BusinessId)
                    return Result<List<AvailableSlotDto>>.Failure(Error.BusinessRule("Çalışan bu işletmeye ait değil."));

                // 3. Hizmet kontrolü
                var service = await _serviceRepository.GetByIdAsync(request.ServiceId, cancellationToken);
                if (service is null)
                    return Result<List<AvailableSlotDto>>.Failure(Error.NotFound("Hizmet", request.ServiceId.ToString()));

                if (!service.IsActive)
                    return Result<List<AvailableSlotDto>>.Failure(Error.BusinessRule("Hizmet aktif değil."));

                if (service.BusinessId != request.BusinessId)
                    return Result<List<AvailableSlotDto>>.Failure(Error.BusinessRule("Hizmet bu işletmeye ait değil."));

                // 4. Çalışan bu hizmeti verebiliyor mu?
                if (!employee.CanProvideService(request.ServiceId))
                    return Result<List<AvailableSlotDto>>.Failure(Error.BusinessRule("Çalışan bu hizmeti veremiyor."));

                // 5. Tarih kontrolü (geçmiş tarih olamaz).
                var nowUtc = _dateTimeService.UtcNow;
                var businessNow = _dateTimeService.ToBusinessLocalTime(nowUtc);
                var date = _dateTimeService.ToBusinessLocalTime(request.Date).Date;

                if (date < businessNow.Date)
                    return Result<List<AvailableSlotDto>>.Failure(Error.BusinessRule("Geçmiş tarih için randevu alınamaz."));

                // 6. Tam gün işletme kapanışı: o gün hiç slot üretilmez.
                if (business.IsFullyClosedOn(date))
                    return Result<List<AvailableSlotDto>>.Success(new List<AvailableSlotDto>());

                // 7. O güne özel çalışma saati haftalık takvimin önüne geçer.
                var specialHours = await _specialHourRepository.FindAsync(
                    s => s.EmployeeId == request.EmployeeId && s.Date == date && !s.IsDeleted,
                    cancellationToken);

                var specialHour = specialHours.FirstOrDefault();

                // 8. Efektif takvim: işletme kapalı günü → override → çalışan
                //    haftalık → işletme haftalık. Null ise gün kapalıdır.
                var effectiveDay = AvailabilityPolicy.ResolveEffectiveDay(
                    business, employee, specialHour, date);

                if (effectiveDay is null)
                    return Result<List<AvailableSlotDto>>.Success(new List<AvailableSlotDto>());

                // 9. O günkü mevcut randevuları getir.
                //    Randevular DB'de UTC saklanır; önceki gün başlayıp bu gün taşan
                //    randevuların da kaçması için UTC penceresi bir gün genişletilir.
                var windowStartUtc = _dateTimeService.ToUtc(date.AddDays(-1));
                var windowEndUtc = _dateTimeService.ToUtc(date.AddDays(1));
                var existingAppointments = await _appointmentRepository.FindWithIncludesAsync(
                    a => a.EmployeeId == request.EmployeeId &&
                         !a.IsDeleted &&
                         a.Status != EnumAppointmentStatus.Cancelled &&
                         a.Status != EnumAppointmentStatus.NoShow &&
                         a.AppointmentDate >= windowStartUtc &&
                         a.AppointmentDate < windowEndUtc,
                    new[] { nameof(Appointment.Service) },
                    cancellationToken);

                // 10. Hizmet süresi ve randevu tamponu.
                var duration = service.DurationInMinutes;
                var bufferMinutes = business.AppointmentBufferMinutes;

                // 11. Yerel duvar saatinde slot adayları oluştur; dönüş değerleri UTC olacak.
                var slots = new List<AvailableSlotDto>();
                var localSlotStart = date.Add(effectiveDay.StartTime);
                var localWorkingEnd = date.Add(effectiveDay.EndTime);

                while (localSlotStart.AddMinutes(duration) <= localWorkingEnd)
                {
                    var localSlotEnd = localSlotStart.AddMinutes(duration);

                    // Mesai + mola.
                    var isWithinSchedule = effectiveDay.Covers(localSlotStart, localSlotEnd);

                    // Onaylı izin yalnızca kesişen aralığı kapatır.
                    var isOnApprovedTimeOff = employee.IsOnApprovedTimeOff(localSlotStart, localSlotEnd);

                    // İşletmenin özel kapanışı (tam gün veya saatlik).
                    var isClosedByBusiness = business.IsClosedBySpecialClosure(localSlotStart, localSlotEnd);

                    // Randevular UTC olduğundan çakışma ve geçmişlik UTC anlarında karşılaştırılır.
                    var slotStartUtc = _dateTimeService.ToUtc(localSlotStart);
                    var slotEndUtc = _dateTimeService.ToUtc(localSlotEnd);
                    var isPast = slotStartUtc < nowUtc;

                    var hasConflict = AvailabilityPolicy.HasAppointmentConflict(
                        existingAppointments,
                        slotStartUtc,
                        slotEndUtc,
                        bufferMinutes,
                        duration);

                    var isAvailable = isWithinSchedule &&
                                      !isOnApprovedTimeOff &&
                                      !isClosedByBusiness &&
                                      !isPast &&
                                      !hasConflict;

                    slots.Add(new AvailableSlotDto
                    {
                        StartTime = slotStartUtc,
                        EndTime = slotEndUtc,
                        IsAvailable = isAvailable
                    });

                    localSlotStart = localSlotStart.AddMinutes(SlotStepMinutes);
                }

                return Result<List<AvailableSlotDto>>.Success(slots);
            }
            catch (Exception)
            {
                // Hata detayı (ex.Message) istemciye sızdırılmaz.
                return Result<List<AvailableSlotDto>>.Failure(
                    Error.Internal("Müsait saatler hesaplanırken bir hata oluştu."));
            }
        }
    }
}
