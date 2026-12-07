using Rezervise.Application.Features.Appointments.Queries.GetAvailableSlots;
using Rezervise.Application.Features.Employees.Commands.ApproveTimeOff;
using Rezervise.Application.Features.Employees.Commands.CancelTimeOff;
using Rezervise.Application.Features.Employees.Commands.CreateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.CreateTimeOff;
using Rezervise.Application.Features.Employees.Commands.DeleteTimeOff;
using Rezervise.Application.Features.Employees.Commands.UpdateTimeOff;
using Rezervise.Application.Features.Employees.Queries.GetAvailableEmployees;
using Rezervise.Application.Features.Employees.Queries.GetTimeOffs;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Madde 4: tarih bazlı izin yönetimi ve tarihe özel çalışma saati.
/// Yetki, çakışma, zaman sınırları ve müsaitlik entegrasyonu doğrulanır.
/// </summary>
public class EmployeeLeaveManagementTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid EmployeeUserId = Guid.NewGuid();
    private static readonly Guid OtherUserId = Guid.NewGuid();
    private static readonly Guid EmployeeId = Guid.NewGuid();
    private static readonly Guid ServiceId = Guid.NewGuid();

    // 2026-11-23 Pazartesi. İşletme saat dilimi +03:00.
    private static readonly DateTime MondayLocal = new(2026, 11, 23, 9, 0, 0);
    private static readonly DateTime ReferenceUtcNow = new(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc);

    // ===== OLUŞTURMA =====

    [Fact]
    public async Task Create_ShouldCreateFullDayLeave_WhenManagerCreates()
    {
        var (handler, timeOffRepo, _) = CreateCreateHandler(TestCurrentUserService.For(OwnerId));

        var result = await handler.Handle(new CreateTimeOffCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = OwnerId,
            StartDate = new DateTime(2026, 12, 10, 14, 0, 0),
            EndDate = new DateTime(2026, 12, 11, 0, 0, 0),
            IsFullDay = true,
            Type = EnumTimeOffType.Vacation,
            Reason = "Yıllık izin"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var leave = Assert.Single(timeOffRepo.Items);
        Assert.Equal(EmployeeId, leave.EmployeeId);
        Assert.Equal(BusinessId, leave.BusinessId);
        Assert.Equal(OwnerId, leave.CreatedByUserId);
        Assert.True(leave.IsFullDay);
        Assert.Equal(new DateTime(2026, 12, 10), leave.StartDate);
        Assert.Equal(new DateTime(2026, 12, 12).AddTicks(-1), leave.EndDate);
        // İşletme yöneticisinin oluşturduğu izin onay gerektirmez.
        Assert.Equal(EnumTimeOffStatus.Approved, leave.Status);
        Assert.Equal(OwnerId.ToString(), leave.ApprovedBy);
    }

    [Fact]
    public async Task Create_ShouldAllowEmployeeToCreateOwnLeave()
    {
        var (handler, timeOffRepo, _) = CreateCreateHandler(TestCurrentUserService.For(EmployeeUserId));

        var result = await handler.Handle(new CreateTimeOffCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = EmployeeUserId,
            StartDate = MondayLocal.AddHours(2),
            EndDate = MondayLocal.AddHours(4),
            IsFullDay = false,
            Type = EnumTimeOffType.PersonalLeave
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(timeOffRepo.Items);
    }

    [Fact]
    public async Task Create_ShouldReject_WhenEmployeeCreatesLeaveForSomeoneElse()
    {
        var (handler, timeOffRepo, _) = CreateCreateHandler(TestCurrentUserService.For(OtherUserId));

        var result = await handler.Handle(new CreateTimeOffCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = OtherUserId,
            StartDate = MondayLocal.AddHours(2),
            EndDate = MondayLocal.AddHours(4),
            IsFullDay = false,
            Type = EnumTimeOffType.Vacation
        }, CancellationToken.None);

        // Yetki reddi 403 olarak doner (kimlik dogrulama basarili, izin yok).
        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public async Task Create_ShouldRejectOverlappingLeave()
    {
        var (handler, _, timeOffRepo) = CreateCreateHandler(TestCurrentUserService.For(OwnerId));
        var existing = NewLeave(MondayLocal.AddHours(9), MondayLocal.AddHours(11));
        await timeOffRepo.AddAsync(existing);

        var result = await handler.Handle(new CreateTimeOffCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = OwnerId,
            StartDate = MondayLocal.AddHours(10),
            EndDate = MondayLocal.AddHours(12),
            IsFullDay = false,
            Type = EnumTimeOffType.Vacation
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CONFLICT", result.Error!.Code);
    }

    [Fact]
    public async Task Create_ShouldAllowMultipleNonOverlappingRangesOnSameDay()
    {
        var (handler, _, timeOffRepo) = CreateCreateHandler(TestCurrentUserService.For(OwnerId));
        await timeOffRepo.AddAsync(NewLeave(MondayLocal.AddHours(9), MondayLocal.AddHours(11)));

        var result = await handler.Handle(new CreateTimeOffCommand
        {
            EmployeeId = EmployeeId,
            OwnerId = OwnerId,
            StartDate = MondayLocal.AddHours(13),
            EndDate = MondayLocal.AddHours(15),
            IsFullDay = false,
            Type = EnumTimeOffType.PersonalLeave
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, timeOffRepo.Items.Count);
    }

    // ===== LİSTELEME =====

    [Fact]
    public async Task GetList_ShouldFilterByDateRange()
    {
        var inRange = NewLeave(new DateTime(2026, 12, 10, 10, 0, 0), new DateTime(2026, 12, 10, 12, 0, 0));
        var outOfRange = NewLeave(new DateTime(2027, 1, 5, 10, 0, 0), new DateTime(2027, 1, 5, 12, 0, 0));
        var (handler, _, _) = CreateListHandler(TestCurrentUserService.For(OwnerId), inRange, outOfRange);

        var result = await handler.Handle(new GetTimeOffsQuery
        {
            EmployeeId = EmployeeId,
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 31)
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value!);
        Assert.Equal(inRange.Id, item.Id);
        Assert.Equal(BusinessId, item.BusinessId);
    }

    [Fact]
    public async Task GetList_ShouldReject_WhenEmployeeRequestsAnotherEmployeesLeaves()
    {
        var (handler, _, _) = CreateListHandler(TestCurrentUserService.For(OtherUserId));

        var result = await handler.Handle(new GetTimeOffsQuery { EmployeeId = EmployeeId }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UNAUTHORIZED", result.Error!.Code);
    }

    [Fact]
    public async Task GetList_ShouldAllowEmployeeToSeeOwnLeaves()
    {
        var leave = NewLeave(MondayLocal.AddHours(9), MondayLocal.AddHours(11));
        var (handler, _, _) = CreateListHandler(TestCurrentUserService.For(EmployeeUserId), leave);

        var result = await handler.Handle(new GetTimeOffsQuery { EmployeeId = EmployeeId }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
    }

    // ===== GÜNCELLEME / SİLME =====

    [Fact]
    public async Task Update_ShouldReject_WhenLeaveAlreadyStarted()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var started = NewLeave(clock.Now.AddHours(-2), clock.Now.AddHours(2));
        var (handler, _, _) = CreateUpdateHandler(clock, TestCurrentUserService.For(OwnerId), started);

        var result = await handler.Handle(new UpdateTimeOffCommand
        {
            EmployeeId = EmployeeId,
            TimeOffId = started.Id,
            OwnerId = OwnerId,
            StartDate = clock.Now.AddDays(1),
            EndDate = clock.Now.AddDays(2),
            IsFullDay = true,
            Type = EnumTimeOffType.Vacation
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BUSINESS_RULE_VIOLATION", result.Error!.Code);
    }

    [Fact]
    public async Task Update_ShouldUpdate_WhenLeaveHasNotStarted()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var future = NewLeave(clock.Now.AddDays(2), clock.Now.AddDays(3));
        var (handler, _, timeOffRepo) = CreateUpdateHandler(clock, TestCurrentUserService.For(OwnerId), future);

        var result = await handler.Handle(new UpdateTimeOffCommand
        {
            EmployeeId = EmployeeId,
            TimeOffId = future.Id,
            OwnerId = OwnerId,
            StartDate = clock.Now.AddDays(4),
            EndDate = clock.Now.AddDays(5),
            IsFullDay = true,
            Type = EnumTimeOffType.SickLeave,
            Reason = "Güncellendi"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(EnumTimeOffType.SickLeave, timeOffRepo.Items.Single().Type);
        Assert.Equal("Güncellendi", timeOffRepo.Items.Single().Reason);
    }

    [Fact]
    public async Task Delete_ShouldReject_WhenLeaveAlreadyStarted()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var started = NewLeave(clock.Now.AddHours(-2), clock.Now.AddHours(2));
        var (handler, _, _) = CreateDeleteHandler(clock, TestCurrentUserService.For(OwnerId), started);

        var result = await handler.Handle(new DeleteTimeOffCommand
        {
            EmployeeId = EmployeeId,
            TimeOffId = started.Id,
            OwnerId = OwnerId
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BUSINESS_RULE_VIOLATION", result.Error!.Code);
    }

    // ===== İPTAL YETKİLERİ =====

    [Fact]
    public async Task Cancel_ShouldAllowEmployeeBeforeStart()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var future = NewLeave(clock.Now.AddDays(1), clock.Now.AddDays(2));
        var (handler, _, _) = CreateCancelHandler(clock, TestCurrentUserService.For(EmployeeUserId), future);

        var result = await handler.Handle(new CancelTimeOffCommand
        {
            EmployeeId = EmployeeId,
            TimeOffId = future.Id,
            OwnerId = EmployeeUserId
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Cancel_ShouldRejectEmployeeAfterStart()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var started = NewLeave(clock.Now.AddHours(-1), clock.Now.AddHours(2));
        var (handler, _, _) = CreateCancelHandler(clock, TestCurrentUserService.For(EmployeeUserId), started);

        var result = await handler.Handle(new CancelTimeOffCommand
        {
            EmployeeId = EmployeeId,
            TimeOffId = started.Id,
            OwnerId = EmployeeUserId
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UNAUTHORIZED", result.Error!.Code);
    }

    [Fact]
    public async Task Cancel_ShouldAllowManagerAfterStart()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var started = NewLeave(clock.Now.AddHours(-1), clock.Now.AddHours(2));
        var (handler, _, _) = CreateCancelHandler(clock, TestCurrentUserService.For(OwnerId), started);

        var result = await handler.Handle(new CancelTimeOffCommand
        {
            EmployeeId = EmployeeId,
            TimeOffId = started.Id,
            OwnerId = OwnerId
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Cancel_ShouldReject_WhenLeaveExpired()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var expired = NewLeave(clock.Now.AddDays(-3), clock.Now.AddDays(-2));
        var (handler, _, _) = CreateCancelHandler(clock, TestCurrentUserService.For(OwnerId), expired);

        var result = await handler.Handle(new CancelTimeOffCommand
        {
            EmployeeId = EmployeeId,
            TimeOffId = expired.Id,
            OwnerId = OwnerId
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BUSINESS_RULE_VIOLATION", result.Error!.Code);
    }

    // ===== MÜSAİTLİK ENTEGRASYONU =====

    [Fact]
    public async Task AvailableEmployees_ShouldIncludeEmployeeWithSpecialWorkingHours()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var special = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2026, 11, 23), TimeSpan.FromHours(20), TimeSpan.FromHours(22));

        var handler = new GetAvailableEmployeesQueryHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Appointment>(),
            new FakeRepository<Service>(new[] { TestData.NewService(BusinessId, ServiceId, 30) }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<EmployeeSpecialWorkingHour>(new[] { special }),
            clock);

        var result = await handler.Handle(new GetAvailableEmployeesQuery
        {
            BusinessId = BusinessId,
            ServiceId = ServiceId,
            // Yerel 20:00 = UTC 17:00 (Pazartesi).
            AppointmentDate = new DateTime(2026, 11, 23, 17, 0, 0, DateTimeKind.Utc)
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
    }

    [Fact]
    public async Task Approve_ShouldReject_WhenLeaveAlreadyStarted()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var started = NewLeave(clock.Now.AddHours(-1), clock.Now.AddHours(2));

        var handler = new ApproveTimeOffCommandHandler(
            new FakeRepository<EmployeeTimeOff>(new[] { started }),
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Appointment>(),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId),
            clock);

        var result = await handler.Handle(new ApproveTimeOffCommand
        {
            TimeOffId = started.Id,
            RequesterId = OwnerId
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BUSINESS_RULE_VIOLATION", result.Error!.Code);
    }

    [Fact]
    public async Task AvailableSlots_ShouldUseSpecialWorkingHours()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var special = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2026, 11, 23), TimeSpan.FromHours(20), TimeSpan.FromHours(22));

        var handler = CreateAvailableSlotsHandler(clock, new[] { special });

        var result = await handler.Handle(NewSlotsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var slots = result.Value!;
        Assert.NotEmpty(slots);
        // Normal 09:00-18:00 yerine 20:00-22:00 yerel saat kullanılır.
        Assert.Equal(new DateTime(2026, 11, 23, 17, 0, 0, DateTimeKind.Utc), slots[0].StartTime);
        Assert.All(slots, s => Assert.True(s.IsAvailable));
    }

    [Fact]
    public async Task AvailableSlots_ShouldReturnEmpty_WhenSpecialDayClosed()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var special = new EmployeeSpecialWorkingHour(
            EmployeeId, new DateTime(2026, 11, 23), TimeSpan.Zero, TimeSpan.FromHours(1));
        special.Close();

        var handler = CreateAvailableSlotsHandler(clock, new[] { special });

        var result = await handler.Handle(NewSlotsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public async Task AvailableSlots_ShouldMarkFullDayLeaveUnavailable()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var employee = NewEmployeeWithUser();

        var fullDay = new EmployeeTimeOff(
            Guid.NewGuid(), EmployeeId, BusinessId,
            new DateTime(2026, 11, 23), new DateTime(2026, 11, 24).AddTicks(-1),
            true, EnumTimeOffType.Vacation, OwnerId);
        fullDay.Approve(OwnerId.ToString());
        employee.AddTimeOff(fullDay);

        var handler = new GetAvailableSlotsQueryHandler(
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Service>(new[] { TestData.NewService(BusinessId, ServiceId, 30) }),
            new FakeRepository<Appointment>(),
            new FakeRepository<EmployeeSpecialWorkingHour>(),
            clock);

        var result = await handler.Handle(NewSlotsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.All(result.Value!, s => Assert.False(s.IsAvailable));
    }

    // ===== HELPERS =====

    private static (CreateTimeOffCommandHandler Handler, FakeRepository<EmployeeTimeOff> TimeOffs, FakeRepository<EmployeeTimeOff> Repo)
        CreateCreateHandler(TestCurrentUserService currentUser)
    {
        var timeOffRepo = new FakeRepository<EmployeeTimeOff>();
        var handler = new CreateTimeOffCommandHandler(
            timeOffRepo,
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            currentUser);

        return (handler, timeOffRepo, timeOffRepo);
    }

    private static (GetTimeOffsQueryHandler Handler, FakeRepository<EmployeeTimeOff> TimeOffs, FakeRepository<EmployeeTimeOff> Repo)
        CreateListHandler(TestCurrentUserService currentUser, params EmployeeTimeOff[] leaves)
    {
        var timeOffRepo = new FakeRepository<EmployeeTimeOff>(leaves);
        var handler = new GetTimeOffsQueryHandler(
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            timeOffRepo,
            currentUser);

        return (handler, timeOffRepo, timeOffRepo);
    }

    private static (UpdateTimeOffCommandHandler Handler, FakeRepository<EmployeeTimeOff> TimeOffs, FakeRepository<EmployeeTimeOff> Repo)
        CreateUpdateHandler(StubDateTimeService clock, TestCurrentUserService currentUser, params EmployeeTimeOff[] leaves)
    {
        var timeOffRepo = new FakeRepository<EmployeeTimeOff>(leaves);
        var handler = new UpdateTimeOffCommandHandler(
            timeOffRepo,
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            currentUser,
            clock);

        return (handler, timeOffRepo, timeOffRepo);
    }

    private static (DeleteTimeOffCommandHandler Handler, FakeRepository<EmployeeTimeOff> TimeOffs, FakeRepository<EmployeeTimeOff> Repo)
        CreateDeleteHandler(StubDateTimeService clock, TestCurrentUserService currentUser, params EmployeeTimeOff[] leaves)
    {
        var timeOffRepo = new FakeRepository<EmployeeTimeOff>(leaves);
        var handler = new DeleteTimeOffCommandHandler(
            timeOffRepo,
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            currentUser,
            clock);

        return (handler, timeOffRepo, timeOffRepo);
    }

    private static (CancelTimeOffCommandHandler Handler, FakeRepository<EmployeeTimeOff> TimeOffs, FakeRepository<EmployeeTimeOff> Repo)
        CreateCancelHandler(StubDateTimeService clock, TestCurrentUserService currentUser, params EmployeeTimeOff[] leaves)
    {
        var timeOffRepo = new FakeRepository<EmployeeTimeOff>(leaves);
        var handler = new CancelTimeOffCommandHandler(
            timeOffRepo,
            new FakeRepository<Employee>(new[] { NewEmployeeWithUser() }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            currentUser,
            clock);

        return (handler, timeOffRepo, timeOffRepo);
    }

    private static GetAvailableSlotsQueryHandler CreateAvailableSlotsHandler(
        StubDateTimeService clock, IEnumerable<EmployeeSpecialWorkingHour> specialHours)
    {
        var employee = NewEmployeeWithUser();

        return new GetAvailableSlotsQueryHandler(
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Service>(new[] { TestData.NewService(BusinessId, ServiceId, 30) }),
            new FakeRepository<Appointment>(),
            new FakeRepository<EmployeeSpecialWorkingHour>(specialHours),
            clock);
    }

    private static Employee NewEmployeeWithUser()
    {
        var employee = TestData.NewEmployee(BusinessId, EmployeeId);
        var user = TestData.NewUser(EmployeeUserId, EnumUserRole.Employee);
        employee.LinkToUser(user);
        AddMondaySchedule(employee);
        return employee;
    }

    private static void AddMondaySchedule(Employee employee)
    {
        TestData.AddEmployeeService(employee, ServiceId);
        TestData.AddEmployeeWorkingHour(employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
    }

    private static Business CreateBusiness()
    {
        var business = TestData.NewBusiness(OwnerId, BusinessId);
        TestData.AddBusinessWorkingHour(business, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
        return business;
    }

    private static EmployeeTimeOff NewLeave(DateTime start, DateTime end) => new(
        Guid.NewGuid(), EmployeeId, BusinessId, start, end,
        false, EnumTimeOffType.Vacation, OwnerId);

    private static GetAvailableSlotsQuery NewSlotsQuery() => new()
    {
        BusinessId = BusinessId,
        EmployeeId = EmployeeId,
        ServiceId = ServiceId,
        Date = new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc)
    };
}
