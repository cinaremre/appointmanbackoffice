using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Availability;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetAvailableEmployees
{
    public class GetAvailableEmployeesQueryHandler : IRequestHandler<GetAvailableEmployeesQuery, Result<List<EmployeeDto>>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<Service> _serviceRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<EmployeeSpecialWorkingHour> _specialHourRepository;
        private readonly IDateTimeService _dateTimeService;

        public GetAvailableEmployeesQueryHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Appointment> appointmentRepository,
            IRepository<Service> serviceRepository,
            IRepository<Business> businessRepository,
            IRepository<EmployeeSpecialWorkingHour> specialHourRepository,
            IDateTimeService dateTimeService)
        {
            _employeeRepository = employeeRepository;
            _appointmentRepository = appointmentRepository;
            _serviceRepository = serviceRepository;
            _businessRepository = businessRepository;
            _specialHourRepository = specialHourRepository;
            _dateTimeService = dateTimeService;
        }

        public async Task<Result<List<EmployeeDto>>> Handle(GetAvailableEmployeesQuery request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. İşletmenin aktif ve randevu kabul eden çalışanlarını getir.
                var employees = await _employeeRepository.FindWithIncludesAsync(
                    e => e.BusinessId == request.BusinessId &&
                         e.IsActive &&
                         e.IsAvailableForBooking &&
                         !e.IsDeleted,
                    new[]
                    {
                        nameof(Employee.EmployeeServices),   // CanProvideService
                        nameof(Employee.WorkingHours),       // haftalık takvim
                        nameof(Employee.TimeOffs),           // izin
                        nameof(Employee.Business)            // BusinessName
                    },
                    cancellationToken);

                var availableEmployees = employees.ToList();

                // 2. Hizmet filtresi
                if (request.ServiceId.HasValue)
                {
                    availableEmployees = availableEmployees
                        .Where(e => e.CanProvideService(request.ServiceId.Value))
                        .ToList();
                }

                // 3. Tarih filtresi - çalışma saati, izin, kapanış ve çakışma kontrolü
                if (request.AppointmentDate.HasValue && request.ServiceId.HasValue)
                {
                    var service = await _serviceRepository.GetByIdAsync(request.ServiceId.Value, cancellationToken);
                    if (service is null)
                        return Result<List<EmployeeDto>>.Failure(Error.NotFound("Hizmet", request.ServiceId.Value.ToString()));

                    var businesses = await _businessRepository.FindWithIncludesAsync(
                        b => b.Id == request.BusinessId && !b.IsDeleted,
                        new[] { nameof(Business.WorkingHours), nameof(Business.SpecialClosures) },
                        cancellationToken);

                    var business = businesses.FirstOrDefault();
                    if (business is null)
                        return Result<List<EmployeeDto>>.Failure(
                            Error.NotFound("İşletme", request.BusinessId.ToString()));

                    var appointmentDate = request.AppointmentDate.Value;

                    // API UTC anı alır; mesai saatleri işletmenin yerel duvar saatidir.
                    var businessLocalStart = _dateTimeService.ToBusinessLocalTime(appointmentDate);
                    var businessLocalEnd = businessLocalStart.AddMinutes(service.DurationInMinutes);

                    // Tam gün işletme kapanışı tüm çalışanları eler.
                    if (business.IsFullyClosedOn(businessLocalStart.Date))
                        return Result<List<EmployeeDto>>.Success(new List<EmployeeDto>());

                    // Çakışma kontrolü UTC anında yapılır.
                    var startTime = appointmentDate;
                    var endTime = startTime.AddMinutes(service.DurationInMinutes);

                    var candidateEmployeeIds = availableEmployees.Select(e => e.Id).ToList();
                    var specialHours = await _specialHourRepository.FindAsync(
                        s => candidateEmployeeIds.Contains(s.EmployeeId) &&
                             s.Date == businessLocalStart.Date &&
                             !s.IsDeleted,
                        cancellationToken);

                    var specialByEmployee = specialHours
                        .GroupBy(s => s.EmployeeId)
                        .ToDictionary(g => g.Key, g => g.First());

                    var scheduleEligible = availableEmployees
                        .Where(e =>
                        {
                            specialByEmployee.TryGetValue(e.Id, out var special);

                            var effectiveDay = AvailabilityPolicy.ResolveEffectiveDay(
                                business, e, special, businessLocalStart.Date);

                            if (effectiveDay is null)
                                return false;

                            if (!effectiveDay.Covers(businessLocalStart, businessLocalEnd))
                                return false;

                            if (business.IsClosedBySpecialClosure(businessLocalStart, businessLocalEnd))
                                return false;

                            return !e.IsOnApprovedTimeOff(businessLocalStart, businessLocalEnd);
                        })
                        .ToList();

                    if (scheduleEligible.Count == 0)
                    {
                        availableEmployees = scheduleEligible;
                    }
                    else
                    {
                        // Çakışma kontrolü tek sorguda yapılır: çalışan başına sorgu (N+1) yerine 1 sorgu.
                        var candidateIds = scheduleEligible.Select(e => e.Id).ToList();

                        // No-show ve iptal edilmiş randevular saati işgal etmez.
                        var conflicts = await _appointmentRepository.FindWithIncludesAsync(
                            a => candidateIds.Contains(a.EmployeeId) &&
                                 a.Status != EnumAppointmentStatus.Cancelled &&
                                 a.Status != EnumAppointmentStatus.NoShow &&
                                 !a.IsDeleted &&
                                 a.AppointmentDate < endTime.AddMinutes(business.AppointmentBufferMinutes) &&
                                 (a.EndTime ?? a.AppointmentDate.AddMinutes(service.DurationInMinutes))
                                     .AddMinutes(business.AppointmentBufferMinutes) > startTime,
                            new[] { nameof(Appointment.Service) },
                            cancellationToken);

                        var busyEmployeeIds = conflicts.Select(a => a.EmployeeId).ToHashSet();

                        availableEmployees = scheduleEligible
                            .Where(e => !busyEmployeeIds.Contains(e.Id))
                            .ToList();
                    }
                }

                // 4. DTO'ya dönüştür
                var dtos = availableEmployees
                    .OrderBy(e => e.DisplayOrder)
                    .Select(e => new EmployeeDto
                    {
                        Id = e.Id,
                        FirstName = e.FirstName,
                        LastName = e.LastName,
                        Title = e.Title,
                        Bio = e.Bio,
                        ProfilePictureUrl = e.ProfilePictureUrl,
                        PhoneNumber = e.PhoneNumber.Value,
                        Email = e.Email?.Value,
                        BusinessId = e.BusinessId,
                        BusinessName = e.Business?.Name,
                        IsActive = e.IsActive,
                        IsAvailableForBooking = e.IsAvailableForBooking,
                        DeactivatedAt = e.DeactivatedAt,
                        DisplayOrder = e.DisplayOrder,
                        CreatedAt = e.CreatedAt,
                        FullName = e.GetFullName(),
                        DisplayName = e.GetDisplayName()
                    })
                    .ToList();

                return Result<List<EmployeeDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<EmployeeDto>>.Failure(
                    Error.Internal("Müsait çalışanlar getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
