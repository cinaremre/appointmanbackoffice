using Rezervise.Application.Features.Employees.Commands.CreateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.CreateTimeOff;
using Rezervise.Application.Features.Employees.Commands.UpdateTimeOff;
using Rezervise.Application.Features.Employees.Queries.GetEmployeePermissions;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Yetki bayrakları işlemi yapan aktörün çalışan kaydında tutulur. Hedef
/// çalışanın geniş yetkileri başka kullanıcıya izin vermez. Bu testler,
/// seed'deki "tam yetkili Hasan" gibi geniş bayraklı çalışanların kayıtlarının
/// başkaları tarafından değiştirilemediğini doğrular.
/// </summary>
public class EmployeeActorPermissionTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid CallerUserId = Guid.NewGuid();
    private static readonly Guid TargetUserId = Guid.NewGuid();

    private static readonly StubDateTimeService Clock = new(
        new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task CreateTimeOff_TargetPermissionDoesNotAuthorizeCaller()
    {
        var target = TestData.NewEmployee(BusinessId);
        target.SetPermission(EnumEmployeePermission.CanAddLeaveForOthers, true);

        var (handler, timeOffs) = CreateTimeOffHandler(CallerUserId, target);

        var result = await handler.Handle(NewCreateTimeOff(target.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.Empty(timeOffs.Items);
    }

    [Fact]
    public async Task CreateTimeOff_CallerWithAddLeavePermission_Succeeds()
    {
        var target = TestData.NewEmployee(BusinessId);
        var caller = TestData.NewEmployee(BusinessId);
        caller.LinkToUser(TestData.NewUser(CallerUserId));
        caller.SetPermission(EnumEmployeePermission.CanAddLeaveForOthers, true);

        var (handler, timeOffs) = CreateTimeOffHandler(CallerUserId, target, caller);

        var result = await handler.Handle(NewCreateTimeOff(target.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var timeOff = Assert.Single(timeOffs.Items);
        Assert.Equal(target.Id, timeOff.EmployeeId);
        // Başka çalışan adına yetkili kullanıcının oluşturduğu izin onaylıdır.
        Assert.Equal(EnumTimeOffStatus.Approved, timeOff.Status);
    }

    [Fact]
    public async Task UpdateTimeOff_TargetPermissionDoesNotAuthorizeCaller()
    {
        var target = TestData.NewEmployee(BusinessId);
        target.SetPermission(EnumEmployeePermission.CanEditOthersLeaves, true);
        var timeOff = NewApprovedTimeOff(target.Id);

        var handler = CreateUpdateTimeOffHandler(CallerUserId, target, timeOff);

        var result = await handler.Handle(NewUpdateTimeOff(target.Id, timeOff.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.Equal(EnumTimeOffStatus.Approved, timeOff.Status);
    }

    [Fact]
    public async Task UpdateTimeOff_CallerWithEditOthersPermission_ResetsToPending()
    {
        var target = TestData.NewEmployee(BusinessId);
        var caller = TestData.NewEmployee(BusinessId);
        caller.LinkToUser(TestData.NewUser(CallerUserId));
        caller.SetPermission(EnumEmployeePermission.CanEditOthersLeaves, true);
        var timeOff = NewApprovedTimeOff(target.Id);

        var handler = CreateUpdateTimeOffHandler(CallerUserId, target, timeOff, caller);

        var result = await handler.Handle(NewUpdateTimeOff(target.Id, timeOff.Id),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        // Çalışanın (yönetici olmayan aktörün) düzenlemesi onaylı izni
        // yeniden onaya düşürür.
        Assert.Equal(EnumTimeOffStatus.Pending, timeOff.Status);
        Assert.Null(timeOff.ApprovedBy);
    }

    [Fact]
    public async Task GetEmployeePermissions_TargetListPermissionDoesNotAuthorizeCaller()
    {
        var target = TestData.NewEmployee(BusinessId);
        target.SetPermission(EnumEmployeePermission.CanListEmployees, true);

        var handler = CreateGetPermissionsHandler(CallerUserId, target);

        var result = await handler.Handle(
            new GetEmployeePermissionsQuery { EmployeeId = target.Id },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public async Task GetEmployeePermissions_CallerListPermissionAllowsViewingOther()
    {
        var target = TestData.NewEmployee(BusinessId);
        var caller = TestData.NewEmployee(BusinessId);
        caller.LinkToUser(TestData.NewUser(CallerUserId));
        caller.SetPermission(EnumEmployeePermission.CanListEmployees, true);

        var handler = CreateGetPermissionsHandler(CallerUserId, target, caller);

        var result = await handler.Handle(
            new GetEmployeePermissionsQuery { EmployeeId = target.Id },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(target.Id, result.Value!.EmployeeId);
        Assert.False(result.Value.IsManager);
    }

    [Fact]
    public async Task CreateSpecialHour_TargetPermissionDoesNotAuthorizeCaller()
    {
        var target = TestData.NewEmployee(BusinessId);
        target.SetPermission(EnumEmployeePermission.CanEditOthersSpecialHours, true);

        var (handler, specialHours) = CreateSpecialHourHandler(CallerUserId, target);

        var result = await handler.Handle(NewCreateSpecialHour(target.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.Empty(specialHours.Items);
    }

    [Fact]
    public async Task CreateSpecialHour_CallerWithOthersPermission_Succeeds()
    {
        var target = TestData.NewEmployee(BusinessId);
        var caller = TestData.NewEmployee(BusinessId);
        caller.LinkToUser(TestData.NewUser(CallerUserId));
        caller.SetPermission(EnumEmployeePermission.CanEditOthersSpecialHours, true);

        var (handler, specialHours) = CreateSpecialHourHandler(CallerUserId, target, caller);

        var result = await handler.Handle(NewCreateSpecialHour(target.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var specialHour = Assert.Single(specialHours.Items);
        Assert.Equal(target.Id, specialHour.EmployeeId);
    }

    private static (CreateTimeOffCommandHandler Handler, FakeRepository<EmployeeTimeOff> TimeOffs)
        CreateTimeOffHandler(Guid callerUserId, params Employee[] employees)
    {
        var timeOffs = new FakeRepository<EmployeeTimeOff>();

        return (new CreateTimeOffCommandHandler(
            timeOffs,
            new FakeRepository<Employee>(employees),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(callerUserId, "Employee")), timeOffs);
    }

    private static UpdateTimeOffCommandHandler CreateUpdateTimeOffHandler(
        Guid callerUserId,
        Employee target,
        EmployeeTimeOff timeOff,
        params Employee[] callers)
    {
        var employees = new List<Employee> { target };
        employees.AddRange(callers);

        return new UpdateTimeOffCommandHandler(
            new FakeRepository<EmployeeTimeOff>(new[] { timeOff }),
            new FakeRepository<Employee>(employees),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(callerUserId, "Employee"),
            Clock);
    }

    private static GetEmployeePermissionsQueryHandler CreateGetPermissionsHandler(
        Guid callerUserId,
        params Employee[] employees)
        => new(
            new FakeRepository<Employee>(employees),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            TestCurrentUserService.For(callerUserId, "Employee"));

    private static (CreateEmployeeSpecialWorkingHourCommandHandler Handler,
        FakeRepository<EmployeeSpecialWorkingHour> SpecialHours)
        CreateSpecialHourHandler(Guid callerUserId, params Employee[] employees)
    {
        var specialHours = new FakeRepository<EmployeeSpecialWorkingHour>();

        return (new CreateEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<Employee>(employees),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            specialHours,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(callerUserId, "Employee")), specialHours);
    }

    private static EmployeeTimeOff NewApprovedTimeOff(Guid employeeId)
    {
        var timeOff = new EmployeeTimeOff(
            Guid.NewGuid(),
            employeeId,
            BusinessId,
            Clock.Now.AddDays(5),
            Clock.Now.AddDays(6),
            true,
            EnumTimeOffType.Vacation,
            OwnerId,
            "Onaylı izin");

        timeOff.Approve(OwnerId.ToString());
        return timeOff;
    }

    private static CreateTimeOffCommand NewCreateTimeOff(Guid employeeId) => new()
    {
        EmployeeId = employeeId,
        BusinessId = BusinessId,
        OwnerId = CallerUserId,
        StartDate = Clock.Now.AddDays(10),
        EndDate = Clock.Now.AddDays(11),
        IsFullDay = true,
        Type = EnumTimeOffType.Vacation,
        Reason = "Başka çalışan adına izin"
    };

    private static UpdateTimeOffCommand NewUpdateTimeOff(Guid employeeId, Guid timeOffId) => new()
    {
        EmployeeId = employeeId,
        TimeOffId = timeOffId,
        BusinessId = BusinessId,
        StartDate = Clock.Now.AddDays(7),
        EndDate = Clock.Now.AddDays(8),
        IsFullDay = true,
        Type = EnumTimeOffType.PersonalLeave,
        Reason = "Güncellendi"
    };

    private static CreateEmployeeSpecialWorkingHourCommand NewCreateSpecialHour(Guid employeeId) => new()
    {
        EmployeeId = employeeId,
        BusinessId = BusinessId,
        OwnerId = CallerUserId,
        Date = Clock.Now.AddDays(12),
        StartTime = TimeSpan.FromHours(10),
        EndTime = TimeSpan.FromHours(16)
    };
}
