using Rezervise.Application.Features.Employees.Commands.CreateEmployee;
using Rezervise.Application.Features.Employees.Queries.GetBusinessSpecialWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetEmployeePermissions;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Persistence.SeedData;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Yetkilendirme modülü seed verisi ve bu geliştirmede eklenen sorgu/komut
/// uçları. Amaç: ilk kurulumda oluşan senaryoların (persona yetki matrisi,
/// izin yaşam döngüsü, özel çalışma saati onay durumları) gerçekten ürün
/// kurallarını kapsadığını doğrulamak.
/// </summary>
public class EmployeeAuthorizationSeedTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid EmployeeUserId = Guid.NewGuid();
    private static readonly Guid OtherUserId = Guid.NewGuid();
    private static readonly Guid EmployeeId = Guid.NewGuid();

    // Sabit referans gün: üretilen tarihler deterministik olsun diye.
    private static readonly DateTime Today = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    // ===== SEED: YETKİ PERSONALARI =====

    [Fact]
    public void AuthorizationScenarios_BindOnlyLinkedEmployees()
    {
        Assert.Equal(3, EmployeeSeed.AuthorizationScenarios.Count);
        Assert.Contains(EmployeeSeed.Emp1Id, EmployeeSeed.AuthorizationScenarios.Keys);
        Assert.Contains(EmployeeSeed.Emp4Id, EmployeeSeed.AuthorizationScenarios.Keys);
        Assert.Contains(EmployeeSeed.Emp6Id, EmployeeSeed.AuthorizationScenarios.Keys);
    }

    [Fact]
    public void FullManager_HasEveryPermission_AndNoApprovalGates()
    {
        var scenario = EmployeeSeed.FullManager;

        Assert.True(scenario.CanListEmployees);
        Assert.True(scenario.CanCreateEmployee);
        Assert.True(scenario.CanCreateEmployeeAccount);
        Assert.True(scenario.CanEditAllWorkingHours);
        Assert.True(scenario.CanEditOwnWorkingHours);
        Assert.True(scenario.CanAddLeaveForOthers);
        Assert.True(scenario.CanRequestOwnLeave);
        Assert.True(scenario.CanEditOthersLeaves);
        Assert.True(scenario.CanEditOwnLeaves);
        Assert.True(scenario.CanEditOthersSpecialHours);
        Assert.True(scenario.CanEditOwnSpecialHours);
        Assert.False(scenario.RequireApprovalForOwnLeave);
        Assert.False(scenario.RequireApprovalForOwnSpecialHours);
    }

    [Fact]
    public void RestrictedEmployee_ManagesOwnRecords_ButNotOthers()
    {
        var scenario = EmployeeSeed.RestrictedEmployee;

        Assert.True(scenario.CanListEmployees);
        Assert.True(scenario.CanEditOwnWorkingHours);
        Assert.True(scenario.CanRequestOwnLeave);
        Assert.True(scenario.CanEditOwnLeaves);
        Assert.True(scenario.CanEditOwnSpecialHours);

        // Başka çalışanlar üzerinde işlem yetkisi yok.
        Assert.False(scenario.CanCreateEmployee);
        Assert.False(scenario.CanCreateEmployeeAccount);
        Assert.False(scenario.CanEditAllWorkingHours);
        Assert.False(scenario.CanAddLeaveForOthers);
        Assert.False(scenario.CanEditOthersLeaves);
        Assert.False(scenario.CanEditOthersSpecialHours);

        // Kendi izin ve özel saat değişiklikleri onaya düşer.
        Assert.True(scenario.RequireApprovalForOwnLeave);
        Assert.True(scenario.RequireApprovalForOwnSpecialHours);
    }

    [Fact]
    public void MinimalEmployee_CanOnlyRequestOwnLeave()
    {
        var scenario = EmployeeSeed.MinimalEmployee;

        Assert.True(scenario.CanRequestOwnLeave);
        Assert.False(scenario.CanListEmployees);
        Assert.False(scenario.CanCreateEmployee);
        Assert.False(scenario.CanCreateEmployeeAccount);
        Assert.False(scenario.CanEditAllWorkingHours);
        Assert.False(scenario.CanEditOwnWorkingHours);
        Assert.False(scenario.CanAddLeaveForOthers);
        Assert.False(scenario.CanEditOthersLeaves);
        Assert.False(scenario.CanEditOwnLeaves);
        Assert.False(scenario.CanEditOthersSpecialHours);
        Assert.False(scenario.CanEditOwnSpecialHours);
        Assert.True(scenario.RequireApprovalForOwnLeave);
        Assert.True(scenario.RequireApprovalForOwnSpecialHours);
    }

    [Fact]
    public void ApplyTo_MapsRequestLeaveToManageOwnTimeOffs()
    {
        var employee = TestData.NewEmployee(BusinessId);

        EmployeeSeed.MinimalEmployee.ApplyTo(employee);

        Assert.True(employee.HasPermission(EnumEmployeePermission.CanRequestOwnLeave));
        Assert.False(employee.HasPermission(EnumEmployeePermission.CanEditOwnLeaves));
        Assert.True(employee.RequireApprovalForOwnLeave);
    }

    [Fact]
    public void ApplyTo_FullManager_OpensEveryPermissionFlag()
    {
        var employee = TestData.NewEmployee(BusinessId);

        EmployeeSeed.FullManager.ApplyTo(employee);

        foreach (var permission in Enum.GetValues<EnumEmployeePermission>())
            Assert.True(employee.HasPermission(permission), $"Beklenen yetki kapalı: {permission}");

        Assert.False(employee.RequireApprovalForOwnLeave);
        Assert.False(employee.SpecialWorkingHourApprovalRequired);
    }

    // ===== SEED: İZİN YAŞAM DÖNGÜSÜ =====

    [Fact]
    public void TimeOffScenario_CoversEveryStatus()
    {
        var items = EmployeeTimeOffSeed.BuildScenario(Today);

        Assert.Contains(items, i => i.Status == EnumTimeOffStatus.Approved);
        Assert.Contains(items, i => i.Status == EnumTimeOffStatus.Pending);
        Assert.Contains(items, i => i.Status == EnumTimeOffStatus.Rejected);
        Assert.Contains(items, i => i.Status == EnumTimeOffStatus.Cancelled);
    }

    [Fact]
    public void TimeOffScenario_ApprovedAndPendingRecords_AreNotSoftDeleted()
    {
        var items = EmployeeTimeOffSeed.BuildScenario(Today);

        Assert.All(
            items.Where(i => i.Status == EnumTimeOffStatus.Approved ||
                             i.Status == EnumTimeOffStatus.Pending),
            i => Assert.False(i.IsDeleted));
    }

    [Fact]
    public void TimeOffScenario_RejectedAndCancelledRecords_AreSoftDeleted()
    {
        var items = EmployeeTimeOffSeed.BuildScenario(Today);

        Assert.All(
            items.Where(i => i.Status == EnumTimeOffStatus.Rejected ||
                             i.Status == EnumTimeOffStatus.Cancelled),
            i => Assert.True(i.IsDeleted));
    }

    [Fact]
    public void TimeOffScenario_ManagerCreatedLeave_IsApprovedWithoutApprovalGate()
    {
        var items = EmployeeTimeOffSeed.BuildScenario(Today);

        var managerLeave = Assert.Single(
            items,
            i => i.EmployeeId == EmployeeSeed.Emp2Id &&
                 i.Status == EnumTimeOffStatus.Approved &&
                 !i.RequiresApproval);

        Assert.NotNull(managerLeave.ApprovedBy);
    }

    [Fact]
    public void TimeOffScenario_EmployeeEditedApprovedLeave_ReturnsToPending()
    {
        var items = EmployeeTimeOffSeed.BuildScenario(Today);

        var edited = Assert.Single(
            items,
            i => i.Reason == EmployeeTimeOffSeed.EmployeeEditedApprovedReason);

        // Onaylı kayıt çalışan tarafından düzenlendiği için tekrar onaya düşer.
        Assert.Equal(EnumTimeOffStatus.Pending, edited.Status);
        Assert.Null(edited.ApprovedBy);
    }

    [Fact]
    public void TimeOffScenario_OwnerEditedApprovedLeave_StaysApproved()
    {
        var items = EmployeeTimeOffSeed.BuildScenario(Today);

        var edited = Assert.Single(
            items,
            i => i.Reason == EmployeeTimeOffSeed.OwnerEditedApprovedReason);

        // İşletme sahibinin düzenlemesi onay gerektirmez; kayıt onaylı kalır
        // ve inceleme bilgisi düzenleyen yöneticiye işaret eder.
        Assert.Equal(EnumTimeOffStatus.Approved, edited.Status);
        Assert.Equal(UserSeed.Owner1Id, edited.ReviewedByUserId);
    }

    // ===== SEED: ÖZEL ÇALIŞMA SAATLERİ =====

    [Fact]
    public void SpecialHourScenario_CoversApprovedPendingRejectedAndClosed()
    {
        var items = EmployeeSpecialWorkingHourSeed.BuildScenario(Today);

        Assert.Contains(items, i => i.Status == EnumApprovalStatus.Approved);
        Assert.Contains(items, i => i.Status == EnumApprovalStatus.Pending);
        Assert.Contains(items, i => i.Status == EnumApprovalStatus.Rejected);
        Assert.Contains(items, i => i.IsClosed);
    }

    [Fact]
    public void SpecialHourScenario_EmployeeAutoApprovedRecord_IsApproved()
    {
        var items = EmployeeSpecialWorkingHourSeed.BuildScenario(Today);

        var autoApproved = Assert.Single(
            items,
            i => i.RequestedByUserId == UserSeed.EmployeeUser1Id && !i.RequiresApproval);

        Assert.Equal(EnumApprovalStatus.Approved, autoApproved.Status);
        Assert.False(autoApproved.IsClosed);
    }

    [Fact]
    public void SpecialHourScenario_ManagerApprovalsUseEmployeesBusinessOwner()
    {
        var items = EmployeeSpecialWorkingHourSeed.BuildScenario(Today);
        var ownerIds = new[] { UserSeed.Owner1Id, UserSeed.Owner2Id, UserSeed.Owner3Id };

        var expectedOwnerByEmployee = new Dictionary<Guid, Guid>
        {
            [EmployeeSeed.Emp1Id] = UserSeed.Owner1Id, // Kadıköy Berberi
            [EmployeeSeed.Emp4Id] = UserSeed.Owner2Id, // Beşiktaş Kuaför
            [EmployeeSeed.Emp6Id] = UserSeed.Owner3Id  // Taksim Tattoo Studio
        };

        var managerRequests = items
            .Where(i => i.RequestedByUserId.HasValue && ownerIds.Contains(i.RequestedByUserId.Value))
            .ToList();

        Assert.NotEmpty(managerRequests);
        Assert.All(managerRequests, item =>
        {
            var expectedOwner = expectedOwnerByEmployee[item.EmployeeId];
            Assert.Equal(expectedOwner.ToString(), item.ApprovedBy);
        });
    }

    [Fact]
    public void SpecialHourScenario_PendingRecord_IsNotApproved()
    {
        var items = EmployeeSpecialWorkingHourSeed.BuildScenario(Today);

        var pendingItems = items.Where(i => i.Status == EnumApprovalStatus.Pending).ToList();

        // Selin ve Kaan'ın onay bekleyen talepleri bulunur.
        Assert.Equal(2, pendingItems.Count);
        Assert.All(pendingItems, pending =>
        {
            // Onay bekleyen kayıt müsaitlik hesabına dahil edilmez.
            Assert.False(pending.IsApproved);
            Assert.Null(pending.ApprovedBy);
        });
    }

    // ===== YENİ SORGU: İŞLETME GENELİ ÖZEL SAATLER =====

    [Fact]
    public async Task GetBusinessSpecialWorkingHours_ManagerSeesAllEmployeesAndStatuses()
    {
        var employee = TestData.NewEmployee(BusinessId);
        var approved = NewSpecialHour(employee.Id, new DateTime(2026, 12, 20));
        approved.Submit(requiresApproval: false, requestedByUserId: OwnerId);
        var pending = NewSpecialHour(employee.Id, new DateTime(2026, 12, 21));
        pending.Submit(requiresApproval: true, requestedByUserId: EmployeeUserId);

        var handler = new GetBusinessSpecialWorkingHoursQueryHandler(
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<EmployeeSpecialWorkingHour>(new[] { approved, pending }),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new GetBusinessSpecialWorkingHoursQuery { BusinessId = BusinessId },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.Count);
        Assert.Contains(result.Value, x => x.Status == EnumApprovalStatus.Approved);
        Assert.Contains(result.Value, x => x.Status == EnumApprovalStatus.Pending);
        Assert.All(result.Value, x => Assert.False(string.IsNullOrWhiteSpace(x.EmployeeName)));
    }

    [Fact]
    public async Task GetBusinessSpecialWorkingHours_FiltersByDateRange()
    {
        var employee = TestData.NewEmployee(BusinessId);
        var inRange = NewSpecialHour(employee.Id, new DateTime(2026, 12, 20));
        var outOfRange = NewSpecialHour(employee.Id, new DateTime(2027, 1, 10));

        var handler = new GetBusinessSpecialWorkingHoursQueryHandler(
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<EmployeeSpecialWorkingHour>(new[] { inRange, outOfRange }),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new GetBusinessSpecialWorkingHoursQuery
            {
                BusinessId = BusinessId,
                StartDate = new DateTime(2026, 12, 1),
                EndDate = new DateTime(2026, 12, 31)
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(inRange.Id, Assert.Single(result.Value!).Id);
    }

    [Fact]
    public async Task GetBusinessSpecialWorkingHours_NonManagerIsForbidden()
    {
        var employee = TestData.NewEmployee(BusinessId);

        var handler = new GetBusinessSpecialWorkingHoursQueryHandler(
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<EmployeeSpecialWorkingHour>(),
            TestCurrentUserService.For(OtherUserId, "Employee"));

        var result = await handler.Handle(
            new GetBusinessSpecialWorkingHoursQuery { BusinessId = BusinessId },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    // ===== YENİ KOMUT: ÇALIŞAN EKLEME YALNIZCA YÖNETİCİ =====

    [Fact]
    public async Task CreateEmployee_NonManagerIsRejected()
    {
        var handler = new CreateEmployeeCommandHandler(
            new FakeRepository<Employee>(),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            new FakeRepository<User>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OtherUserId, "Employee"));

        var result = await handler.Handle(
            new CreateEmployeeCommand
            {
                FirstName = "Yeni",
                LastName = "Çalışan",
                PhoneNumber = "+905550000021",
                BusinessId = BusinessId
            },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UNAUTHORIZED", result.Error!.Code);
    }

    // ===== YENİ SORGU: YETKİ MATRİSİ GÖRÜNTÜLEME =====

    [Fact]
    public async Task GetEmployeePermissions_ManagerSeesAllFlagsOpen()
    {
        var employee = TestData.NewEmployee(BusinessId);

        var handler = new GetEmployeePermissionsQueryHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new GetEmployeePermissionsQuery { EmployeeId = employee.Id },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.IsManager);
        Assert.True(result.Value.CanCreateEmployee);
        Assert.True(result.Value.CanEditAllWorkingHours);
        Assert.True(result.Value.CanAddLeaveForOthers);
        Assert.True(result.Value.CanEditOthersSpecialHours);
        // Yönetici için onay şartı uygulanmaz.
        Assert.False(result.Value.RequireApprovalForOwnLeave);
        Assert.False(result.Value.RequireApprovalForOwnSpecialHours);
    }

    [Fact]
    public async Task GetEmployeePermissions_SelfReflectsStoredMatrix()
    {
        var employee = TestData.NewEmployee(BusinessId);
        employee.LinkToUser(TestData.NewUser(EmployeeUserId));
        employee.SetPermission(EnumEmployeePermission.CanListEmployees, true);
        employee.SetPermission(EnumEmployeePermission.CanEditOwnLeaves, true);

        var handler = new GetEmployeePermissionsQueryHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            TestCurrentUserService.For(EmployeeUserId, "Employee"));

        var result = await handler.Handle(
            new GetEmployeePermissionsQuery { EmployeeId = employee.Id },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.IsManager);
        Assert.True(result.Value.CanListEmployees);
        Assert.True(result.Value.CanEditOwnLeaves);
        Assert.False(result.Value.CanRequestOwnLeave);
        Assert.True(result.Value.RequireApprovalForOwnLeave);
    }

    [Fact]
    public async Task GetEmployeePermissions_OtherEmployeeWithoutListPermissionIsForbidden()
    {
        var employee = TestData.NewEmployee(BusinessId);

        var handler = new GetEmployeePermissionsQueryHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { TestData.NewBusiness(OwnerId, BusinessId) }),
            TestCurrentUserService.For(OtherUserId, "Employee"));

        var result = await handler.Handle(
            new GetEmployeePermissionsQuery { EmployeeId = employee.Id },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    private static EmployeeSpecialWorkingHour NewSpecialHour(Guid employeeId, DateTime date)
        => new(employeeId, date, TimeSpan.FromHours(9), TimeSpan.FromHours(17));
}
