using Rezervise.Application.Features.Appointments.Queries.GetAvailableSlots;
using Rezervise.Application.Features.Employees.Commands.CreateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.DeleteEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeSpecialWorkingHours;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Madde 5: tarih bazlı özel çalışma saatleri (schedule overrides).
/// CRUD, yetki ve "override yoksa normal haftalık takvim" kuralı doğrulanır.
/// </summary>
public class EmployeeScheduleOverrideTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid EmployeeUserId = Guid.NewGuid();
    private static readonly Guid OtherUserId = Guid.NewGuid();
    private static readonly Guid EmployeeId = Guid.NewGuid();
    private static readonly Guid ServiceId = Guid.NewGuid();

    private static readonly DateTime ReferenceUtcNow = new(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime TargetDate = new(2026, 11, 23); // Pazartesi

    [Fact]
    public async Task Create_ShouldPersistOverride_WhenManagerCreates()
    {
        var (handler, repository) = CreateCreateHandler(TestCurrentUserService.For(OwnerId));

        var result = await handler.Handle(new CreateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = OwnerId,
            Date = new DateTime(2026, 12, 20),
            StartTime = TimeSpan.FromHours(10),
            EndTime = TimeSpan.FromHours(15),
            IsClosed = false
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(repository.Items);
        Assert.Equal(EmployeeId, item.EmployeeId);
        Assert.Equal(new DateTime(2026, 12, 20), item.Date);
        Assert.Equal(TimeSpan.FromHours(10), item.StartTime);
        Assert.Equal(TimeSpan.FromHours(15), item.EndTime);
        Assert.False(item.IsClosed);
    }

    [Fact]
    public async Task Create_ShouldReject_WhenCallerIsNotManager()
    {
        var (handler, repository) = CreateCreateHandler(TestCurrentUserService.For(OtherUserId));

        var result = await handler.Handle(new CreateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = OtherUserId,
            Date = new DateTime(2026, 12, 20),
            StartTime = TimeSpan.FromHours(10),
            EndTime = TimeSpan.FromHours(15)
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.Empty(repository.Items);
    }

    [Fact]
    public async Task Create_ShouldRejectDuplicateDate()
    {
        var existing = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2026, 12, 20), TimeSpan.FromHours(10), TimeSpan.FromHours(15));
        var (handler, _) = CreateCreateHandler(TestCurrentUserService.For(OwnerId), existing);

        var result = await handler.Handle(new CreateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = OwnerId,
            Date = new DateTime(2026, 12, 20),
            StartTime = TimeSpan.FromHours(11),
            EndTime = TimeSpan.FromHours(16)
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CONFLICT", result.Error!.Code);
    }

    [Fact]
    public async Task Create_ShouldCreateClosedDay()
    {
        var (handler, repository) = CreateCreateHandler(TestCurrentUserService.For(OwnerId));

        var result = await handler.Handle(new CreateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = OwnerId,
            Date = new DateTime(2026, 12, 25),
            IsClosed = true
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(Assert.Single(repository.Items).IsClosed);
    }

    [Fact]
    public async Task GetList_ShouldFilterByDateRange()
    {
        var inRange = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2026, 12, 20), TimeSpan.FromHours(10), TimeSpan.FromHours(15));
        var outOfRange = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2027, 1, 10), TimeSpan.FromHours(10), TimeSpan.FromHours(15));

        var handler = new GetEmployeeSpecialWorkingHoursQueryHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<EmployeeSpecialWorkingHour>(new[] { inRange, outOfRange }),
            TestCurrentUserService.For(OwnerId));

        var result = await handler.Handle(new GetEmployeeSpecialWorkingHoursQuery
        {
            EmployeeId = EmployeeId,
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 31)
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(inRange.Id, Assert.Single(result.Value!).Id);
    }

    [Fact]
    public async Task GetList_ShouldAllowEmployeeToSeeOwnOverrides()
    {
        var item = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2026, 12, 20), TimeSpan.FromHours(10), TimeSpan.FromHours(15));

        var handler = new GetEmployeeSpecialWorkingHoursQueryHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<EmployeeSpecialWorkingHour>(new[] { item }),
            TestCurrentUserService.For(EmployeeUserId));

        var result = await handler.Handle(
            new GetEmployeeSpecialWorkingHoursQuery { EmployeeId = EmployeeId },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
    }

    [Fact]
    public async Task GetList_ShouldReject_WhenEmployeeRequestsAnotherEmployeesOverrides()
    {
        var handler = new GetEmployeeSpecialWorkingHoursQueryHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<EmployeeSpecialWorkingHour>(),
            TestCurrentUserService.For(OtherUserId));

        var result = await handler.Handle(
            new GetEmployeeSpecialWorkingHoursQuery { EmployeeId = EmployeeId },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UNAUTHORIZED", result.Error!.Code);
    }

    [Fact]
    public async Task Update_ShouldChangeTimes()
    {
        var existing = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2026, 12, 20), TimeSpan.FromHours(10), TimeSpan.FromHours(15));
        var (handler, repository) = CreateUpdateHandler(TestCurrentUserService.For(OwnerId), existing);

        var result = await handler.Handle(new UpdateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = EmployeeId,
            SpecialWorkingHourId = existing.Id,
            OwnerId = OwnerId,
            Date = new DateTime(2026, 12, 20),
            StartTime = TimeSpan.FromHours(11),
            EndTime = TimeSpan.FromHours(16),
            IsClosed = false
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(repository.Items);
        Assert.Equal(TimeSpan.FromHours(11), item.StartTime);
        Assert.Equal(TimeSpan.FromHours(16), item.EndTime);
    }

    [Fact]
    public async Task Update_ShouldReject_WhenCallerIsNotManager()
    {
        var existing = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2026, 12, 20), TimeSpan.FromHours(10), TimeSpan.FromHours(15));
        var (handler, _) = CreateUpdateHandler(TestCurrentUserService.For(OtherUserId), existing);

        var result = await handler.Handle(new UpdateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = EmployeeId,
            SpecialWorkingHourId = existing.Id,
            OwnerId = OtherUserId,
            Date = new DateTime(2026, 12, 20),
            StartTime = TimeSpan.FromHours(11),
            EndTime = TimeSpan.FromHours(16)
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public async Task Delete_ShouldSoftDeleteOverride()
    {
        var existing = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2026, 12, 20), TimeSpan.FromHours(10), TimeSpan.FromHours(15));
        var (handler, repository) = CreateDeleteHandler(TestCurrentUserService.For(OwnerId), existing);

        var result = await handler.Handle(new DeleteEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = EmployeeId,
            SpecialWorkingHourId = existing.Id,
            OwnerId = OwnerId
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(Assert.Single(repository.Items).IsDeleted);
    }

    [Fact]
    public async Task AvailableSlots_ShouldFallBackToWeeklySchedule_WhenNoOverrideExists()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);

        var handler = new GetAvailableSlotsQueryHandler(
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Service>(new[] { TestData.NewService(BusinessId, ServiceId, 30) }),
            new FakeRepository<Appointment>(),
            new FakeRepository<EmployeeSpecialWorkingHour>(),
            clock);

        var result = await handler.Handle(NewSlotsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var slots = result.Value!;
        Assert.NotEmpty(slots);
        // Haftalık takvim 09:00-18:00 yerel; ilk slot UTC 06:00.
        Assert.Equal(new DateTime(2026, 11, 23, 6, 0, 0, DateTimeKind.Utc), slots[0].StartTime);
        Assert.All(slots, s => Assert.True(s.IsAvailable));
    }

    [Fact]
    public async Task AvailableSlots_ShouldFallBackToWeeklySchedule_AfterOverrideDeleted()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var specialRepo = new FakeRepository<EmployeeSpecialWorkingHour>();

        var createHandler = new CreateEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            specialRepo,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var createResult = await createHandler.Handle(new CreateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = OwnerId,
            Date = TargetDate,
            StartTime = TimeSpan.FromHours(20),
            EndTime = TimeSpan.FromHours(22)
        }, CancellationToken.None);

        Assert.True(createResult.IsSuccess);

        var deleteHandler = new DeleteEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            specialRepo,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var deleteResult = await deleteHandler.Handle(new DeleteEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = EmployeeId,
            SpecialWorkingHourId = createResult.Value,
            OwnerId = OwnerId
        }, CancellationToken.None);

        Assert.True(deleteResult.IsSuccess);

        var slotsHandler = new GetAvailableSlotsQueryHandler(
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Service>(new[] { TestData.NewService(BusinessId, ServiceId, 30) }),
            new FakeRepository<Appointment>(),
            specialRepo,
            clock);

        var result = await slotsHandler.Handle(NewSlotsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateTime(2026, 11, 23, 6, 0, 0, DateTimeKind.Utc), result.Value![0].StartTime);
    }

    // ===== HELPERS =====

    private static (CreateEmployeeSpecialWorkingHourCommandHandler Handler, FakeRepository<EmployeeSpecialWorkingHour> Repository)
        CreateCreateHandler(TestCurrentUserService currentUser, params EmployeeSpecialWorkingHour[] items)
    {
        var repository = new FakeRepository<EmployeeSpecialWorkingHour>(items);
        var handler = new CreateEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            repository,
            new FakeUnitOfWork(),
            currentUser);

        return (handler, repository);
    }

    private static (UpdateEmployeeSpecialWorkingHourCommandHandler Handler, FakeRepository<EmployeeSpecialWorkingHour> Repository)
        CreateUpdateHandler(TestCurrentUserService currentUser, params EmployeeSpecialWorkingHour[] items)
    {
        var repository = new FakeRepository<EmployeeSpecialWorkingHour>(items);
        var handler = new UpdateEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            repository,
            new FakeUnitOfWork(),
            currentUser);

        return (handler, repository);
    }

    private static (DeleteEmployeeSpecialWorkingHourCommandHandler Handler, FakeRepository<EmployeeSpecialWorkingHour> Repository)
        CreateDeleteHandler(TestCurrentUserService currentUser, params EmployeeSpecialWorkingHour[] items)
    {
        var repository = new FakeRepository<EmployeeSpecialWorkingHour>(items);
        var handler = new DeleteEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            repository,
            new FakeUnitOfWork(),
            currentUser);

        return (handler, repository);
    }

    private static Employee NewEmployeeWithUser()
    {
        var employee = TestData.NewEmployee(BusinessId, EmployeeId);
        employee.LinkToUser(TestData.NewUser(EmployeeUserId, EnumUserRole.Employee));
        TestData.AddEmployeeService(employee, ServiceId);
        TestData.AddEmployeeWorkingHour(employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
        return employee;
    }

    private static Business CreateBusiness()
    {
        var business = TestData.NewBusiness(OwnerId, BusinessId);
        TestData.AddBusinessWorkingHour(business, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
        return business;
    }

    private static GetAvailableSlotsQuery NewSlotsQuery() => new()
    {
        BusinessId = BusinessId,
        EmployeeId = EmployeeId,
        ServiceId = ServiceId,
        Date = new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc)
    };
}
