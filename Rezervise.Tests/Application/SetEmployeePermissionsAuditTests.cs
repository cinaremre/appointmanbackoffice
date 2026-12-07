using Rezervise.Application.Features.Employees.Commands.SetEmployeePermissions;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Yetki atama handler'ı: audit kaydının sabit action adıyla yazıldığını,
/// null bırakılan alanların mevcut yetkiyi koruduğunu (kısmi güncelleme)
/// ve yeni bayrakların kalıcı olduğunu doğrular.
/// </summary>
public class SetEmployeePermissionsAuditTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();

    [Fact]
    public async Task SetPermissions_WritesAuditWithStableActionName()
    {
        var employee = TestData.NewEmployee(BusinessId);
        var audit = new TestAdminAuditSink();

        var result = await CreateHandler(employee, audit).Handle(new SetEmployeePermissionsCommand
        {
            BusinessId = BusinessId,
            EmployeeId = employee.Id,
            CanCreateEmployee = true,
            Reason = "Yetki devri"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(employee.CanCreateEmployee);

        var entry = Assert.Single(audit.Entries);
        Assert.Equal("OwnerUpdateEmployeePermissions", entry.Action);
        Assert.Equal("Yetki devri", entry.Reason);
    }

    [Fact]
    public async Task SetPermissions_NullFieldsPreserveExistingValues()
    {
        var employee = TestData.NewEmployee(BusinessId);
        employee.SetPermission(EnumEmployeePermission.CanListEmployees, true);
        employee.SetPermission(EnumEmployeePermission.CanCreateEmployee, true);

        // Yalnizca tek alan gonderilir; digerleri null.
        var result = await CreateHandler(employee, new TestAdminAuditSink())
            .Handle(new SetEmployeePermissionsCommand
            {
                BusinessId = BusinessId,
                EmployeeId = employee.Id,
                CanEditAllWorkingHours = true
            }, CancellationToken.None);

        Assert.True(result.IsSuccess);

        // Gonderilmeyen bayraklar korunur, gonderilen uygulanir.
        Assert.True(employee.CanListEmployees);
        Assert.True(employee.CanCreateEmployee);
        Assert.True(employee.CanEditAllWorkingHours);
    }

    [Fact]
    public async Task SetPermissions_AppliesNewFlagsIndependently()
    {
        var employee = TestData.NewEmployee(BusinessId);

        var result = await CreateHandler(employee, new TestAdminAuditSink())
            .Handle(new SetEmployeePermissionsCommand
            {
                BusinessId = BusinessId,
                EmployeeId = employee.Id,
                CanEditOthersLeaves = true,
                CanEditOwnLeaves = true,
                CanManageOwnTimeOffs = false,
                CanEditOthersSpecialHours = true,
                RequireApprovalForOwnLeave = false
            }, CancellationToken.None);

        Assert.True(result.IsSuccess);

        Assert.True(employee.CanEditOthersLeaves);
        Assert.True(employee.HasPermission(EnumEmployeePermission.CanEditOwnLeaves));
        Assert.False(employee.HasPermission(EnumEmployeePermission.CanRequestOwnLeave));
        Assert.True(employee.CanEditOthersSpecialHours);
        Assert.False(employee.RequireApprovalForOwnLeave);
    }

    [Fact]
    public async Task SetPermissions_SpecialWorkingHourApprovalFlagIsApplied()
    {
        var employee = TestData.NewEmployee(BusinessId);

        // Varsayilan olarak onay istenir.
        Assert.True(employee.SpecialWorkingHourApprovalRequired);

        var result = await CreateHandler(employee, new TestAdminAuditSink())
            .Handle(new SetEmployeePermissionsCommand
            {
                BusinessId = BusinessId,
                EmployeeId = employee.Id,
                SpecialWorkingHourApprovalRequired = false
            }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(employee.SpecialWorkingHourApprovalRequired);
    }

    [Fact]
    public async Task SetPermissions_NonManagerIsForbidden_AndNothingChanges()
    {
        var employee = TestData.NewEmployee(BusinessId);
        var audit = new TestAdminAuditSink();

        var handler = new SetEmployeePermissionsCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(Guid.NewGuid(), "Employee"),
            audit,
            new TestAdminAuditContext());

        var result = await handler.Handle(new SetEmployeePermissionsCommand
        {
            BusinessId = BusinessId,
            EmployeeId = employee.Id,
            CanCreateEmployee = true
        }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.False(employee.CanCreateEmployee);
        Assert.Empty(audit.Entries);
    }

    private static SetEmployeePermissionsCommandHandler CreateHandler(
        Employee employee,
        TestAdminAuditSink audit)
        => new(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            audit,
            new TestAdminAuditContext());
}
