using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Features.Appointments.Commands.CreateAppointment;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Randevu oluşturma, istemciden gelen saate güvenmeden müsaitliği
/// backend'de yeniden doğrular: tarihe özel çalışma saati, haftalık
/// takvim, izin ve işletme kapanışı kuralları sunucu tarafında uygulanır.
/// </summary>
public class CreateAppointmentCommandHandlerTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid ServiceId = Guid.NewGuid();
    private static readonly Guid EmployeeId = Guid.NewGuid();

    // 2027-01-04 Pazartesi; yerel saat UTC+3.
    private static readonly DateTime NowUtc = new(2027, 1, 3, 20, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime LocalTenUtc = new(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime LocalTwentyUtc = new(2027, 1, 4, 17, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Handle_ShouldRejectSlotOutsideSpecialWorkingHour()
    {
        // Özel saat 20:00-22:00; istek yerel 10:00. İstemci saati yok sayılır.
        var specialHour = new EmployeeSpecialWorkingHour(
            EmployeeId,
            new DateTime(2027, 1, 4),
            TimeSpan.FromHours(20),
            TimeSpan.FromHours(22));

        var sut = CreateSut(specialHour);

        var result = await sut.Handle(NewCommand(LocalTenUtc), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Contains("çalışmıyor", result.Error!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Handle_ShouldAcceptSpecialWorkingHourOutsideBusinessWeeklyHours()
    {
        // İşletme haftalık 09:00-18:00 olsa da çalışanın özel saati 20:00-22:00 geçerlidir.
        var specialHour = new EmployeeSpecialWorkingHour(
            EmployeeId,
            new DateTime(2027, 1, 4),
            TimeSpan.FromHours(20),
            TimeSpan.FromHours(22));

        var sut = CreateSut(specialHour);

        var result = await sut.Handle(NewCommand(LocalTwentyUtc), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task Handle_ShouldRejectSlotDuringApprovedFullDayLeave()
    {
        var employee = CreateEmployee();
        var timeOff = new EmployeeTimeOff(
            employee.Id,
            BusinessId,
            new DateTime(2027, 1, 4, 0, 0, 0),
            new DateTime(2027, 1, 5, 0, 0, 0),
            isFullDay: true,
            EnumTimeOffType.Vacation,
            OwnerId);
        timeOff.Approve(OwnerId.ToString());
        employee.AddTimeOff(timeOff);

        var sut = CreateSut(null, employee);

        var result = await sut.Handle(NewCommand(LocalTenUtc), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Contains("izinde", result.Error!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Handle_ShouldRejectSlotDuringBusinessSpecialClosure()
    {
        var business = CreateBusiness();
        business.AddSpecialClosure(new BusinessSpecialClosure(
            BusinessId,
            new DateTime(2027, 1, 4),
            new DateTime(2027, 1, 4),
            isFullDay: true,
            reason: "Tatil"));

        var sut = CreateSut(null, business: business);

        var result = await sut.Handle(NewCommand(LocalTenUtc), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Contains("kapalı", result.Error!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Handle_ShouldRejectSlotInsideAppointmentBuffer()
    {
        var business = CreateBusiness();
        business.SetAppointmentBufferMinutes(15);

        var guard = new FakeBookingGuard();
        guard.AddConflict(
            EmployeeId,
            new DateTime(2027, 1, 4, 6, 30, 0, DateTimeKind.Utc),
            new DateTime(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc));

        var sut = CreateSut(null, business: business, guard: guard);

        // Mevcut randevu 10:00'da bitiyor; 15 dk tampon nedeniyle 10:10 uygun değil.
        var result = await sut.Handle(
            NewCommand(new DateTime(2027, 1, 4, 7, 10, 0, DateTimeKind.Utc)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CONFLICT", result.Error!.Code);
    }

    [Fact]
    public async Task SeriesLimit_ShouldSkipWithoutBlacklistingCustomer()
    {
        var active = new[] { 1, 2 }.Select(day => new Appointment(Guid.NewGuid(), CustomerId,
            BusinessId, ServiceId, EmployeeId, LocalTenUtc.AddDays(day), null, validateDate: false)).ToArray();
        var sut = CreateSut(null, appointments: active);
        var command = NewCommand(LocalTenUtc);
        command.SeriesId = Guid.NewGuid();

        var result = await sut.Handle(command, CancellationToken.None);

        Assert.Equal("CONFLICT", result.Error?.Code);
        Assert.Contains("Aktif randevu", result.Error!.Message);
    }

    private static CreateAppointmentCommand NewCommand(DateTime appointmentDateUtc) => new()
    {
        UserId = CustomerId,
        BusinessId = BusinessId,
        ServiceId = ServiceId,
        EmployeeId = EmployeeId,
        AppointmentDate = appointmentDateUtc
    };

    private static Business CreateBusiness()
    {
        var business = TestData.NewBusiness(OwnerId, BusinessId);
        TestData.AddBusinessWorkingHour(
            business, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
        return business;
    }

    private static Employee CreateEmployee()
    {
        var employee = TestData.NewEmployee(BusinessId, EmployeeId);
        TestData.AddEmployeeService(employee, ServiceId);
        TestData.AddEmployeeWorkingHour(
            employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
        return employee;
    }

    private static CreateAppointmentCommandHandler CreateSut(
        EmployeeSpecialWorkingHour? specialHour,
        Employee? employee = null,
        Business? business = null,
        FakeBookingGuard? guard = null,
        Appointment[]? appointments = null)
    {
        return new CreateAppointmentCommandHandler(
            new FakeRepository<Appointment>(appointments ?? Array.Empty<Appointment>()),
            new FakeRepository<Business>(new[] { business ?? CreateBusiness() }),
            new FakeRepository<Service>(new[] { TestData.NewService(BusinessId, ServiceId, 30) }),
            new FakeRepository<Employee>(new[] { employee ?? CreateEmployee() }),
            new FakeRepository<User>(new[] { TestData.NewUser(CustomerId) }),
            new FakeRepository<BlacklistEntry>(),
            new FakeRepository<IdempotencyRecord>(),
            new FakeRepository<EmployeeSpecialWorkingHour>(
                specialHour is null ? Array.Empty<EmployeeSpecialWorkingHour>() : new[] { specialHour }),
            guard ?? new FakeBookingGuard(),
            new StubDateTimeService(NowUtc),
            new FakeUnitOfWork(),
            new RezerviseMetrics(),
            TestCurrentUserService.For(CustomerId));
    }
}

