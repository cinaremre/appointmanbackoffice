using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Yetki matrisi: her bayragin bagimsiz degerlendirildigini, isletme
/// yoneticisinin kosulsuz yetkili oldugunu ve kendi/baskasi ayrimini dogrular.
/// </summary>
public class EmployeePermissionMatrixTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid EmployeeUserId = Guid.NewGuid();
    private static readonly Guid OtherUserId = Guid.NewGuid();

    [Fact]
    public void HasPermission_EachFlagIsIndependent()
    {
        var employee = TestData.NewEmployee(BusinessId);

        // Varsayilan olarak hicbir self-servis yetkisi yoktur.
        Assert.False(employee.HasPermission(EnumEmployeePermission.CanListEmployees));
        Assert.False(employee.HasPermission(EnumEmployeePermission.CanEditOwnWorkingHours));
        Assert.False(employee.HasPermission(EnumEmployeePermission.CanEditOwnLeaves));
        Assert.False(employee.HasPermission(EnumEmployeePermission.CanRequestOwnLeave));

        employee.SetPermission(EnumEmployeePermission.CanEditOwnLeaves, true);

        // Yalnizca istenen bayrak acilir; talep yetkisi etkilenmez.
        Assert.True(employee.HasPermission(EnumEmployeePermission.CanEditOwnLeaves));
        Assert.False(employee.HasPermission(EnumEmployeePermission.CanRequestOwnLeave));
    }

    [Fact]
    public void EnsurePermission_ManagerIsAlwaysAllowed()
    {
        var employee = TestData.NewEmployee(BusinessId);

        var error = EmployeeAuthorizationHelper.EnsurePermission(
            employee, isManager: true, EnumEmployeePermission.CanCreateEmployee, "yetkisiz");

        Assert.Null(error);
    }

    [Fact]
    public void EnsurePermission_MissingFlag_ReturnsForbidden()
    {
        var employee = TestData.NewEmployee(BusinessId);

        var error = EmployeeAuthorizationHelper.EnsurePermission(
            employee, isManager: false, EnumEmployeePermission.CanCreateEmployee, "yetkisiz");

        Assert.NotNull(error);
        Assert.Equal("FORBIDDEN", error!.Code);
    }

    [Fact]
    public void CanActOnEmployee_UsesOwnPermissionForSelfAndOthersPermissionForOthers()
    {
        var employee = TestData.NewEmployee(BusinessId);
        employee.LinkToUser(TestData.NewUser(EmployeeUserId));
        employee.SetPermission(EnumEmployeePermission.CanEditOwnWorkingHours, true);

        // Kendi kaydi: CanEditOwnWorkingHours yeterli.
        Assert.True(EmployeeAuthorizationHelper.CanActOnEmployee(
            employee, EmployeeUserId, isManager: false,
            EnumEmployeePermission.CanEditOwnWorkingHours,
            EnumEmployeePermission.CanEditAllWorkingHours));

        // Baska kullanici: CanEditAllWorkingHours gerekir ve verilmemis.
        Assert.False(EmployeeAuthorizationHelper.CanActOnEmployee(
            employee, OtherUserId, isManager: false,
            EnumEmployeePermission.CanEditOwnWorkingHours,
            EnumEmployeePermission.CanEditAllWorkingHours));
    }

    [Fact]
    public async Task UpdateWorkingHours_OwnWithoutPermission_IsForbidden()
    {
        var employee = TestData.NewEmployee(BusinessId);
        employee.LinkToUser(TestData.NewUser(EmployeeUserId));

        var result = await CreateHandler(EmployeeUserId, employee)
            .Handle(NewWorkingHoursRequest(employee.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public async Task UpdateWorkingHours_OwnWithPermission_Succeeds()
    {
        var employee = TestData.NewEmployee(BusinessId);
        employee.LinkToUser(TestData.NewUser(EmployeeUserId));
        employee.SetPermission(EnumEmployeePermission.CanEditOwnWorkingHours, true);

        var result = await CreateHandler(EmployeeUserId, employee)
            .Handle(NewWorkingHoursRequest(employee.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task UpdateWorkingHours_OthersWithoutCanEditAll_IsForbidden()
    {
        var employee = TestData.NewEmployee(BusinessId);
        employee.LinkToUser(TestData.NewUser(EmployeeUserId));

        // Baska kullanici, yalnizca kendi saat yetkisi var.
        employee.SetPermission(EnumEmployeePermission.CanEditOwnWorkingHours, true);

        var result = await CreateHandler(OtherUserId, employee)
            .Handle(NewWorkingHoursRequest(employee.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public async Task UpdateWorkingHours_TargetEmployeeFlags_DoNotAuthorizeCaller()
    {
        // Yetki bayrakları hedef çalışanın değil, işlemi yapan aktörün
        // kaydındadır. Hedef çalışanın geniş yetkisi başkasına izin vermez.
        var target = TestData.NewEmployee(BusinessId);
        target.SetPermission(EnumEmployeePermission.CanEditAllWorkingHours, true);

        var result = await CreateHandler(OtherUserId, target)
            .Handle(NewWorkingHoursRequest(target.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public async Task UpdateWorkingHours_OthersWithCallerCanEditAll_Succeeds()
    {
        var target = TestData.NewEmployee(BusinessId);
        var caller = TestData.NewEmployee(BusinessId);
        caller.LinkToUser(TestData.NewUser(OtherUserId));
        caller.SetPermission(EnumEmployeePermission.CanEditAllWorkingHours, true);

        var result = await CreateHandler(OtherUserId, target, caller)
            .Handle(NewWorkingHoursRequest(target.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    private static UpdateEmployeeWorkingHoursCommandHandler CreateHandler(
        Guid callerUserId,
        params Employee[] employees)
    {
        var workingHourRepository = new FakeRepository<EmployeeWorkingHour>(
            employees.SelectMany(e => e.WorkingHours));

        return new(
            new FakeRepository<Employee>(employees),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            workingHourRepository,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(callerUserId, "Employee"));
    }

    private static UpdateEmployeeWorkingHoursCommand NewWorkingHoursRequest(Guid employeeId) => new()
    {
        EmployeeId = employeeId,
        BusinessId = BusinessId,
        WorkingHours = new List<EmployeeWorkingHourInput>
        {
            new()
            {
                DayOfWeek = DayOfWeek.Monday,
                StartTime = TimeSpan.FromHours(9),
                EndTime = TimeSpan.FromHours(17)
            }
        }
    };
}
