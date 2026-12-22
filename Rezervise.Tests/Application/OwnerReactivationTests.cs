using Rezervise.Application.Features.Employees.Commands.ActivateEmployee;
using Rezervise.Application.Features.Employees.Commands.DeactivateEmployee;
using Rezervise.Application.Features.Employees.Queries.GetAvailableEmployees;
using Rezervise.Application.Features.Employees.Queries.GetEmployeesByBusiness;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Events.Employee;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Isletme sahibi kendi calisan kaydini pasiflestirse bile sahiplik ve
/// yonetim yetkilerini korur. Iskten ayrilan diger calisanlarin mevcut
/// yeniden aktiflestirme yasagi degismez.
/// </summary>
public class OwnerReactivationTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid ServiceId = Guid.NewGuid();
    private static readonly Guid EmployeeId = Guid.NewGuid();
    private static readonly DateTime NowUtc = new(2026, 11, 23, 5, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SlotUtc = new(2026, 11, 23, 7, 0, 0, DateTimeKind.Utc);

    private static (Employee OwnerEmployee, Business Business) NewOwnerScenario(bool withWorkingHours = true)
    {
        var owner = TestData.NewUser(OwnerId, EnumUserRole.BusinessOwner);
        var employee = TestData.NewEmployee(BusinessId, EmployeeId);
        employee.LinkToUser(owner);
        if (withWorkingHours)
            TestData.AddEmployeeWorkingHour(employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));

        var business = TestData.NewBusiness(OwnerId, BusinessId);
        TestData.AddBusinessWorkingHour(business, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
        return (employee, business);
    }

    [Fact]
    public async Task Owner_CanDeactivateAndReactivateOwnEmployeeRecord()
    {
        var (ownerEmployee, business) = NewOwnerScenario();
        var employees = new FakeRepository<Employee>(new[] { ownerEmployee });
        var businesses = new FakeRepository<Business>(new[] { business });
        var unitOfWork = new FakeUnitOfWork();
        var currentUser = TestCurrentUserService.For(OwnerId, "BusinessOwner");

        var deactivateHandler = new DeactivateEmployeeCommandHandler(
            employees, businesses, unitOfWork, currentUser);
        var deactivated = await deactivateHandler.Handle(new DeactivateEmployeeCommand
        {
            EmployeeId = ownerEmployee.Id,
            BusinessId = BusinessId,
            OwnerId = OwnerId,
            Reason = "Ara verdim"
        }, CancellationToken.None);

        Assert.True(deactivated.IsSuccess, deactivated.Error?.Message);
        Assert.False(ownerEmployee.IsActive);
        Assert.False(ownerEmployee.IsAvailableForBooking);
        Assert.NotNull(ownerEmployee.DeactivatedAt);

        var activateHandler = new ActivateEmployeeCommandHandler(
            employees, businesses, unitOfWork, currentUser);
        var activated = await activateHandler.Handle(new ActivateEmployeeCommand
        {
            EmployeeId = ownerEmployee.Id,
            BusinessId = BusinessId,
            OwnerId = OwnerId
        }, CancellationToken.None);

        Assert.True(activated.IsSuccess, activated.Error?.Message);
        Assert.True(ownerEmployee.IsActive);
        Assert.True(ownerEmployee.IsAvailableForBooking);
        Assert.Null(ownerEmployee.DeactivatedAt);
        Assert.Null(ownerEmployee.DeactivationReason);
        Assert.Contains(ownerEmployee.DomainEvents, e => e is EmployeeActivatedEvent);
    }

    [Fact]
    public async Task Owner_CanStillManageBusinessWhileOwnEmployeeRecordIsInactive()
    {
        var (ownerEmployee, business) = NewOwnerScenario();
        ownerEmployee.Deactivate("Ara verdim");

        var handler = new GetEmployeesByBusinessQueryHandler(
            new FakeRepository<Employee>(new[] { ownerEmployee }),
            new FakeRepository<Business>(new[] { business }),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(new GetEmployeesByBusinessQuery
        {
            BusinessId = BusinessId,
            IsActive = false
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Single(result.Value);
        Assert.False(result.Value[0].IsActive);
    }

    [Fact]
    public async Task InactiveOwner_IsNotListedAsAvailableEmployee()
    {
        var (ownerEmployee, business) = NewOwnerScenario();
        TestData.AddEmployeeService(ownerEmployee, ServiceId);
        ownerEmployee.Deactivate("Ara verdim");

        var other = TestData.NewEmployee(BusinessId, Guid.NewGuid());
        TestData.AddEmployeeService(other, ServiceId);

        var handler = new GetAvailableEmployeesQueryHandler(
            new FakeRepository<Employee>(new[] { ownerEmployee, other }),
            new FakeRepository<Appointment>(Array.Empty<Appointment>()),
            new FakeRepository<Service>(new[] { TestData.NewService(BusinessId, ServiceId, 30) }),
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<EmployeeSpecialWorkingHour>(),
            new StubDateTimeService(NowUtc));

        var result = await handler.Handle(new GetAvailableEmployeesQuery
        {
            BusinessId = BusinessId,
            ServiceId = ServiceId,
            AppointmentDate = SlotUtc
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        var only = Assert.Single(result.Value);
        Assert.Equal(other.Id, only.Id);
    }

    [Fact]
    public async Task UnauthorizedUser_CannotReactivateOwnerEmployeeRecord()
    {
        var (ownerEmployee, business) = NewOwnerScenario();
        ownerEmployee.Deactivate("Ara verdim");
        var outsiderId = Guid.NewGuid();

        var handler = new ActivateEmployeeCommandHandler(
            new FakeRepository<Employee>(new[] { ownerEmployee }),
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(outsiderId, "Customer"));

        // Istek govdesinde sahip kimligi taklit edilse bile JWT kimligi esastir.
        var result = await handler.Handle(new ActivateEmployeeCommand
        {
            EmployeeId = ownerEmployee.Id,
            BusinessId = BusinessId,
            OwnerId = OwnerId
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("UNAUTHORIZED", result.Error!.Code);
        Assert.False(ownerEmployee.IsActive);
    }

    [Fact]
    public async Task OtherBusinessOwner_CannotReactivateEmployee()
    {
        var (ownerEmployee, business) = NewOwnerScenario();
        ownerEmployee.Deactivate("Ara verdim");
        var otherOwnerId = Guid.NewGuid();

        var handler = new ActivateEmployeeCommandHandler(
            new FakeRepository<Employee>(new[] { ownerEmployee }),
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(otherOwnerId, "BusinessOwner"));

        var result = await handler.Handle(new ActivateEmployeeCommand
        {
            EmployeeId = ownerEmployee.Id,
            BusinessId = Guid.NewGuid(),
            OwnerId = otherOwnerId
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.False(ownerEmployee.IsActive);
    }

    [Fact]
    public async Task DepartedNonOwnerEmployee_StillCannotBeReactivated()
    {
        var business = TestData.NewBusiness(OwnerId, BusinessId);
        var employee = TestData.NewEmployee(BusinessId, Guid.NewGuid());
        employee.Deactivate("Ayrildi");

        var handler = new ActivateEmployeeCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(new ActivateEmployeeCommand
        {
            EmployeeId = employee.Id,
            BusinessId = BusinessId,
            OwnerId = OwnerId
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("EMPLOYEE_REACTIVATION_NOT_ALLOWED", result.Error!.Code);
        Assert.False(employee.IsActive);
    }
}
