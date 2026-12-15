using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Features.Appointments.Commands.CreateAppointment;
using Rezervise.Application.Features.Appointments.Queries.GetAppointmentById;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Kullanıcı hesabı olmayan (misafir) randevular: ad-soyad zorunluluğu,
/// müşteri biçimleri arasındaki çakışma, yetki ve detayda adın dönmesi.
/// </summary>
public class GuestAppointmentTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid ServiceId = Guid.NewGuid();
    private static readonly Guid EmployeeId = Guid.NewGuid();

    // 2027-01-04 Pazartesi; yerel saat UTC+3. 10:00 yerel = 07:00 UTC.
    private static readonly DateTime NowUtc = new(2027, 1, 3, 20, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime MondayTenLocalUtc = new(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Handle_ShouldStoreGuestNamesAndLeaveUserIdNull_WhenOwnerCreates()
    {
        var appointments = new FakeRepository<Appointment>();
        var sut = CreateSut(appointments, OwnerId);

        var result = await sut.Handle(
            NewGuestCommand("Ayşe", "Yılmaz"),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var appointment = Assert.Single(appointments.Items);
        Assert.Equal(result.Value, appointment.Id);
        Assert.Null(appointment.UserId);
        Assert.Equal("Ayşe", appointment.GuestFirstName);
        Assert.Equal("Yılmaz", appointment.GuestLastName);
        Assert.Equal("+905551112233", appointment.GuestPhoneNumber);
        Assert.Equal("Ayşe Yılmaz", appointment.GetCustomerFullName());
        Assert.Equal("+905551112233", appointment.GetCustomerPhoneNumber());
    }

    [Fact]
    public async Task Handle_ShouldAllowLinkedEmployee_ToCreateGuestAppointment()
    {
        var callerId = Guid.NewGuid();
        var employee = CreateEmployee();
        employee.LinkToUser(TestData.NewUser(callerId));

        var appointments = new FakeRepository<Appointment>();
        var sut = CreateSut(appointments, callerId, employee: employee);

        var result = await sut.Handle(
            NewGuestCommand("Mehmet", "Demir"),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Null(Assert.Single(appointments.Items).UserId);
    }

    [Fact]
    public async Task Handle_ShouldForbidUnrelatedUser_FromCreatingGuestAppointment()
    {
        var appointments = new FakeRepository<Appointment>();
        var sut = CreateSut(appointments, Guid.NewGuid());

        var result = await sut.Handle(
            NewGuestCommand("Ayşe", "Yılmaz"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.Empty(appointments.Items);
    }

    [Fact]
    public async Task Detail_ShouldReturnGuestFullName_WhenAppointmentHasNoUser()
    {
        var business = CreateBusiness();
        var employee = CreateEmployee();
        var appointment = TestData.NewGuestAppointment(
            Guid.NewGuid(), "Zeynep", "Kaya", "0212 555 44 33", BusinessId, ServiceId, EmployeeId,
            MondayTenLocalUtc);

        NavigationSetter.LinkAppointment(appointment, business, employee);
        NavigationSetter.SetService(appointment, TestData.NewService(BusinessId, ServiceId));

        var sut = new GetAppointmentByIdQueryHandler(
            new FakeRepository<Appointment>(new[] { appointment }),
            new FakeRepository<Employee>(new[] { employee }),
            TestCurrentUserService.For(OwnerId));

        var result = await sut.Handle(
            new GetAppointmentByIdQuery { AppointmentId = appointment.Id },
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Null(result.Value!.UserId);
        Assert.Equal("Zeynep Kaya", result.Value.UserFullName);
        Assert.Null(result.Value.UserEmail);
        Assert.Equal("+902125554433", result.Value.UserPhoneNumber);
    }

    [Fact]
    public void Entity_ShouldRequireGuestPhone()
    {
        Assert.Throws<DomainException>(() => new Appointment(
            BusinessId,
            ServiceId,
            EmployeeId,
            MondayTenLocalUtc,
            "Ayşe",
            "Yılmaz",
            guestPhoneNumber: "  "));
    }

    [Fact]
    public void Entity_ShouldRejectGuestNameWhenUserIsAlsoSet()
    {
        Assert.Throws<DomainException>(() => new Appointment(
            Guid.NewGuid(),
            CustomerId,
            BusinessId,
            ServiceId,
            EmployeeId,
            MondayTenLocalUtc,
            notes: null,
            validateDate: false,
            guestFirstName: "Ayşe",
            guestLastName: "Yılmaz"));
    }

    [Fact]
    public void Entity_ShouldRejectTooShortGuestName()
    {
        Assert.Throws<DomainException>(() => new Appointment(
            BusinessId,
            ServiceId,
            EmployeeId,
            MondayTenLocalUtc,
            "A",
            "Yılmaz",
            "0555 111 22 33"));
    }

    [Fact]
    public void Validator_ShouldRequireGuestNames_WhenUserIdMissing()
    {
        var validator = new CreateAppointmentCommandValidator(new StubDateTimeService(NowUtc));
        var command = NewGuestCommand(string.Empty, string.Empty);

        var validation = validator.Validate(command);

        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, e => e.PropertyName == nameof(command.GuestFirstName));
        Assert.Contains(validation.Errors, e => e.PropertyName == nameof(command.GuestLastName));
    }

    [Fact]
    public void Validator_ShouldRejectBothCustomerFormsTogether()
    {
        var validator = new CreateAppointmentCommandValidator(new StubDateTimeService(NowUtc));
        var command = NewGuestCommand("Ayşe", "Yılmaz");
        command.UserId = CustomerId;

        var validation = validator.Validate(command);

        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, e => e.PropertyName == nameof(command.GuestFirstName));
        Assert.Contains(validation.Errors, e => e.PropertyName == nameof(command.GuestLastName));
    }

    [Fact]
    public void Validator_ShouldRequireGuestPhone_WhenUserIdMissing()
    {
        var validator = new CreateAppointmentCommandValidator(new StubDateTimeService(NowUtc));
        var command = NewGuestCommand("Ayşe", "Yılmaz");
        command.GuestPhoneNumber = null;

        var validation = validator.Validate(command);

        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, e => e.PropertyName == nameof(command.GuestPhoneNumber));
    }

    [Fact]
    public void Validator_ShouldRejectInvalidGuestPhone()
    {
        var validator = new CreateAppointmentCommandValidator(new StubDateTimeService(NowUtc));
        var command = NewGuestCommand("Ayşe", "Yılmaz");
        command.GuestPhoneNumber = "123";

        var validation = validator.Validate(command);

        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, e => e.PropertyName == nameof(command.GuestPhoneNumber));
    }

    [Fact]
    public void Validator_ShouldRejectGuestPhone_WhenUserIdGiven()
    {
        var validator = new CreateAppointmentCommandValidator(new StubDateTimeService(NowUtc));
        var command = NewGuestCommand("Ayşe", "Yılmaz");
        command.UserId = CustomerId;

        var validation = validator.Validate(command);

        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, e => e.PropertyName == nameof(command.GuestPhoneNumber));
    }

    private static CreateAppointmentCommand NewGuestCommand(
        string firstName,
        string lastName) => new()
    {
        UserId = null,
        GuestFirstName = firstName,
        GuestLastName = lastName,
        GuestPhoneNumber = "0555 111 22 33",
        BusinessId = BusinessId,
        ServiceId = ServiceId,
        EmployeeId = EmployeeId,
        AppointmentDate = MondayTenLocalUtc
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
        FakeRepository<Appointment> appointments,
        Guid callerId,
        Employee? employee = null)
    {
        return new CreateAppointmentCommandHandler(
            appointments,
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<Service>(new[] { TestData.NewService(BusinessId, ServiceId, 30) }),
            new FakeRepository<Employee>(new[] { employee ?? CreateEmployee() }),
            new FakeRepository<User>(new[]
            {
                TestData.NewUser(OwnerId, EnumUserRole.BusinessOwner),
                TestData.NewUser(callerId)
            }),
            new FakeRepository<BlacklistEntry>(),
            new FakeRepository<IdempotencyRecord>(),
            new FakeRepository<EmployeeSpecialWorkingHour>(),
            new FakeBookingGuard(),
            new StubDateTimeService(NowUtc),
            new FakeUnitOfWork(),
            new RezerviseMetrics(),
            TestCurrentUserService.For(callerId));
    }
}
