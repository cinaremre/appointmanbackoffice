using Rezervise.Application.Features.Employees.Commands.ApproveEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.CreateEmployeeSpecialWorkingHour;
using Rezervise.Application.Features.Employees.Commands.SetEmployeePermissions;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours;
using Rezervise.Application.Features.Employees.Commands.UpdateTimeOff;
using Rezervise.Application.Features.Employees.Queries.GetEmployeesByBusiness;
using Rezervise.Domain.Availability;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Yetkilendirme modülü: çalışan bazlı self-servis yetkileri, izin düzenleme
/// onay akışı, özel çalışma saati onayı ve çalışan listeleme yetkisi.
/// </summary>
public class EmployeeAuthorizationModuleTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid EmployeeUserId = Guid.NewGuid();
    private static readonly Guid OtherUserId = Guid.NewGuid();
    private static readonly Guid EmployeeId = Guid.NewGuid();

    private static readonly DateTime ReferenceUtcNow = new(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc);

    // ===== YETKİ ATAMA =====

    [Fact]
    public async Task SetPermissions_ManagerUpdatesFlags_AndWritesAudit()
    {
        var employee = CreateEmployee();
        var audit = new TestAdminAuditSink();

        var handler = new SetEmployeePermissionsCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            audit,
            new TestAdminAuditContext());

        var result = await handler.Handle(new SetEmployeePermissionsCommand
        {
            BusinessId = BusinessId,
            EmployeeId = employee.Id,
            CanListEmployees = true,
            CanManageOwnWorkingHours = true,
            CanManageOwnTimeOffs = true,
            CanManageOwnSpecialWorkingHours = true,
            SpecialWorkingHourApprovalRequired = false,
            Reason = "Yetki devri"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(employee.CanListEmployees);
        Assert.True(employee.CanManageOwnWorkingHours);
        Assert.True(employee.CanManageOwnTimeOffs);
        Assert.True(employee.CanManageOwnSpecialWorkingHours);
        Assert.False(employee.SpecialWorkingHourApprovalRequired);
        var entry = Assert.Single(audit.Entries);
        Assert.Equal("OwnerUpdateEmployeePermissions", entry.Action);
        Assert.Equal("Yetki devri", entry.Reason);
    }

    [Fact]
    public async Task SetPermissions_NonManagerIsForbidden()
    {
        var employee = CreateEmployee();

        var handler = new SetEmployeePermissionsCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OtherUserId, "Employee"),
            new TestAdminAuditSink(),
            new TestAdminAuditContext());

        var result = await handler.Handle(new SetEmployeePermissionsCommand
        {
            BusinessId = BusinessId,
            EmployeeId = employee.Id,
            CanListEmployees = true
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.False(employee.CanListEmployees);
    }

    // ===== ÇALIŞAN LİSTELEME =====

    [Fact]
    public async Task GetEmployeesByBusiness_EmployeeWithListPermissionSucceeds()
    {
        var caller = CreateEmployee(userId: EmployeeUserId);
        caller.UpdateAuthorization(true, false, false, false, true);

        var handler = new GetEmployeesByBusinessQueryHandler(
            new FakeRepository<Employee>(new[] { caller }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var result = await handler.Handle(new GetEmployeesByBusinessQuery
        {
            BusinessId = BusinessId
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
        Assert.True(result.Value![0].CanListEmployees);
    }

    [Fact]
    public async Task GetEmployeesByBusiness_EmployeeWithoutListPermissionIsForbidden()
    {
        var caller = CreateEmployee(userId: EmployeeUserId);

        var handler = new GetEmployeesByBusinessQueryHandler(
            new FakeRepository<Employee>(new[] { caller }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var result = await handler.Handle(new GetEmployeesByBusinessQuery
        {
            BusinessId = BusinessId
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public async Task GetEmployeesByBusiness_ManagerSucceeds()
    {
        var employee = CreateEmployee();

        var handler = new GetEmployeesByBusinessQueryHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(new GetEmployeesByBusinessQuery
        {
            BusinessId = BusinessId
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
    }

    // ===== ÖZEL ÇALIŞMA SAATİ YETKİSİ/ONAYI =====

    [Fact]
    public async Task CreateSpecialWorkingHour_EmployeeWithApprovalRequired_CreatesPending()
    {
        var employee = CreateEmployee(userId: EmployeeUserId);
        employee.UpdateAuthorization(false, false, false, true, true);

        var specialHours = new FakeRepository<EmployeeSpecialWorkingHour>();

        var handler = new CreateEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            specialHours,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var result = await handler.Handle(new CreateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = employee.Id,
            BusinessId = BusinessId,
            Date = new DateTime(2026, 11, 23),
            StartTime = TimeSpan.FromHours(10),
            EndTime = TimeSpan.FromHours(16)
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(specialHours.Items);
        Assert.Equal(EnumApprovalStatus.Pending, item.Status);
    }

    [Fact]
    public async Task CreateSpecialWorkingHour_EmployeeWithoutApprovalRequirement_CreatesApproved()
    {
        var employee = CreateEmployee(userId: EmployeeUserId);
        employee.UpdateAuthorization(false, false, false, true, false);

        var specialHours = new FakeRepository<EmployeeSpecialWorkingHour>();

        var handler = new CreateEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            specialHours,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var result = await handler.Handle(new CreateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = employee.Id,
            BusinessId = BusinessId,
            Date = new DateTime(2026, 11, 24),
            StartTime = TimeSpan.FromHours(10),
            EndTime = TimeSpan.FromHours(16)
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(specialHours.Items);
        Assert.Equal(EnumApprovalStatus.Approved, item.Status);
    }

    [Fact]
    public async Task CreateSpecialWorkingHour_OtherEmployeeIsForbidden()
    {
        var employee = CreateEmployee();

        var handler = new CreateEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<EmployeeSpecialWorkingHour>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OtherUserId, "Employee"));

        var result = await handler.Handle(new CreateEmployeeSpecialWorkingHourCommand
        {
            EmployeeId = employee.Id,
            BusinessId = BusinessId,
            Date = new DateTime(2026, 11, 25),
            StartTime = TimeSpan.FromHours(10),
            EndTime = TimeSpan.FromHours(16)
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public async Task ApproveSpecialWorkingHour_ManagerApprovesPending()
    {
        var employee = CreateEmployee();
        var specialHour = new EmployeeSpecialWorkingHour(
            employee.Id, new DateTime(2026, 11, 26),
            TimeSpan.FromHours(10), TimeSpan.FromHours(16));
        specialHour.SubmitForApproval();

        var handler = new ApproveEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<EmployeeSpecialWorkingHour>(new[] { specialHour }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(new ApproveEmployeeSpecialWorkingHourCommand
        {
            SpecialWorkingHourId = specialHour.Id,
            EmployeeId = employee.Id,
            BusinessId = BusinessId
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(EnumApprovalStatus.Approved, specialHour.Status);
        Assert.Equal(OwnerId.ToString(), specialHour.ApprovedBy);
    }

    [Fact]
    public async Task ApproveSpecialWorkingHour_NonManagerIsForbidden()
    {
        var employee = CreateEmployee();
        var specialHour = new EmployeeSpecialWorkingHour(
            employee.Id, new DateTime(2026, 11, 27),
            TimeSpan.FromHours(10), TimeSpan.FromHours(16));
        specialHour.SubmitForApproval();

        var handler = new ApproveEmployeeSpecialWorkingHourCommandHandler(
            new FakeRepository<EmployeeSpecialWorkingHour>(new[] { specialHour }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OtherUserId, "Employee"));

        var result = await handler.Handle(new ApproveEmployeeSpecialWorkingHourCommand
        {
            SpecialWorkingHourId = specialHour.Id,
            EmployeeId = employee.Id,
            BusinessId = BusinessId
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.Equal(EnumApprovalStatus.Pending, specialHour.Status);
    }

    [Fact]
    public void PendingSpecialWorkingHour_DoesNotOverrideWeeklySchedule()
    {
        var business = CreateBusiness();
        TestData.AddBusinessWorkingHour(
            business, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));

        var employee = CreateEmployee();
        TestData.AddEmployeeWorkingHour(
            employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(17));

        var pending = new EmployeeSpecialWorkingHour(
            employee.Id, new DateTime(2026, 11, 23),
            TimeSpan.FromHours(20), TimeSpan.FromHours(22));
        pending.SubmitForApproval();

        var effective = AvailabilityPolicy.ResolveEffectiveDay(
            business, employee, pending, new DateTime(2026, 11, 23));

        Assert.NotNull(effective);
        Assert.Equal(AvailabilitySource.EmployeeWeekly, effective!.Source);
        Assert.Equal(TimeSpan.FromHours(17), effective.EndTime);
    }

    [Fact]
    public void ApprovedSpecialWorkingHour_OverridesWeeklySchedule()
    {
        var business = CreateBusiness();
        TestData.AddBusinessWorkingHour(
            business, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));

        var employee = CreateEmployee();
        TestData.AddEmployeeWorkingHour(
            employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(17));

        var approved = new EmployeeSpecialWorkingHour(
            employee.Id, new DateTime(2026, 11, 23),
            TimeSpan.FromHours(20), TimeSpan.FromHours(22));
        approved.Approve(OwnerId.ToString());

        var effective = AvailabilityPolicy.ResolveEffectiveDay(
            business, employee, approved, new DateTime(2026, 11, 23));

        Assert.NotNull(effective);
        Assert.Equal(AvailabilitySource.EmployeeOverride, effective!.Source);
        Assert.Equal(TimeSpan.FromHours(20), effective.StartTime);
    }

    // ===== İZİN DÜZENLEME ONAY AKIŞI =====

    [Fact]
    public async Task UpdateTimeOff_ManagerEditingApproved_StaysApproved()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var timeOff = CreateApprovedTimeOff(clock);

        var handler = CreateUpdateHandler(clock, CreateEmployee(), timeOff,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(NewUpdateRequest(clock, timeOff),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(EnumTimeOffStatus.Approved, timeOff.Status);
        Assert.Equal(OwnerId.ToString(), timeOff.ApprovedBy);
    }

    [Fact]
    public async Task UpdateTimeOff_EmployeeEditingApprovedWithPermission_ResetsToPending()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var timeOff = CreateApprovedTimeOff(clock);
        var employee = CreateEmployee(userId: EmployeeUserId);
        employee.UpdateAuthorization(false, false, true, false, true);
        // Kendi iznini duzenleme ayri bir bayraktir; CanManageOwnTimeOffs yetmez.
        employee.SetPermission(EnumEmployeePermission.CanEditOwnLeaves, true);

        var handler = CreateUpdateHandler(clock, employee, timeOff,
            TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var result = await handler.Handle(NewUpdateRequest(clock, timeOff),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(EnumTimeOffStatus.Pending, timeOff.Status);
        Assert.Null(timeOff.ApprovedBy);
    }

    [Fact]
    public async Task UpdateTimeOff_EmployeeWithoutPermission_IsForbidden()
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var timeOff = CreateApprovedTimeOff(clock);
        var employee = CreateEmployee(userId: EmployeeUserId);

        var handler = CreateUpdateHandler(clock, employee, timeOff,
            TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var result = await handler.Handle(NewUpdateRequest(clock, timeOff),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.Equal(EnumTimeOffStatus.Approved, timeOff.Status);
    }

    // ===== HAFTALIK ÇALIŞMA SAATİ YETKİSİ =====

    [Fact]
    public async Task UpdateWorkingHours_EmployeeWithOwnPermissionSucceeds()
    {
        var employee = CreateEmployee(userId: EmployeeUserId);
        employee.UpdateAuthorization(false, true, false, false, true);

        var handler = new UpdateEmployeeWorkingHoursCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<EmployeeWorkingHour>(employee.WorkingHours),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var result = await handler.Handle(new UpdateEmployeeWorkingHoursCommand
        {
            EmployeeId = employee.Id,
            BusinessId = BusinessId,
            WorkingHours = new List<
                Rezervise.Application.Common.DTOs.EmployeeWorkingHourInput>
            {
                new()
                {
                    DayOfWeek = DayOfWeek.Tuesday,
                    StartTime = TimeSpan.FromHours(10),
                    EndTime = TimeSpan.FromHours(16)
                }
            }
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var hour = Assert.Single(employee.WorkingHours);
        Assert.Equal(DayOfWeek.Tuesday, hour.DayOfWeek);
    }

    [Fact]
    public async Task UpdateWorkingHours_EmployeeWithoutOwnPermissionIsDenied()
    {
        var employee = CreateEmployee(userId: EmployeeUserId);

        var handler = new UpdateEmployeeWorkingHoursCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeRepository<EmployeeWorkingHour>(employee.WorkingHours),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var result = await handler.Handle(new UpdateEmployeeWorkingHoursCommand
        {
            EmployeeId = employee.Id,
            BusinessId = BusinessId,
            WorkingHours = new List<
                Rezervise.Application.Common.DTOs.EmployeeWorkingHourInput>
            {
                new()
                {
                    DayOfWeek = DayOfWeek.Tuesday,
                    StartTime = TimeSpan.FromHours(10),
                    EndTime = TimeSpan.FromHours(16)
                }
            }
        }, CancellationToken.None);

        // Yetki reddi 403 olarak doner (kimlik dogrulama basarili, izin yok).
        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    // ===== HELPERS =====

    private static Business CreateBusiness()
        => TestData.NewBusiness(OwnerId, BusinessId);

    private static Employee CreateEmployee(Guid? userId = null)
    {
        var employee = TestData.NewEmployee(BusinessId, EmployeeId);
        if (userId.HasValue)
            employee.LinkToUser(TestData.NewUser(userId.Value));

        return employee;
    }

    private static EmployeeTimeOff CreateApprovedTimeOff(StubDateTimeService clock)
    {
        var timeOff = new EmployeeTimeOff(
            Guid.NewGuid(), EmployeeId, BusinessId,
            clock.Now.AddDays(2), clock.Now.AddDays(3),
            true, EnumTimeOffType.Vacation, OwnerId, "İzin");

        timeOff.Approve(OwnerId.ToString());
        return timeOff;
    }

    private static UpdateTimeOffCommand NewUpdateRequest(
        StubDateTimeService clock,
        EmployeeTimeOff timeOff) => new()
        {
            EmployeeId = EmployeeId,
            TimeOffId = timeOff.Id,
            BusinessId = BusinessId,
            StartDate = clock.Now.AddDays(4),
            EndDate = clock.Now.AddDays(5),
            IsFullDay = true,
            Type = EnumTimeOffType.SickLeave,
            Reason = "Güncellendi"
        };

    private static UpdateTimeOffCommandHandler CreateUpdateHandler(
        StubDateTimeService clock,
        Employee employee,
        EmployeeTimeOff timeOff,
        TestCurrentUserService currentUser)
        => new(
            new FakeRepository<EmployeeTimeOff>(new[] { timeOff }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { CreateBusiness() }),
            new FakeUnitOfWork(),
            currentUser,
            clock);
}
