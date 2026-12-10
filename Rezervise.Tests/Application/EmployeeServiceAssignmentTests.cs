using Rezervise.Application.Features.Appointments.Queries.GetAvailableSlots;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeServices;
using Rezervise.Application.Features.Services.Commands.AssignEmployeesToService;
using Rezervise.Application.Features.Services.Commands.RemoveEmployeeFromService;
using Rezervise.Domain.Entities;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

public class EmployeeServiceAssignmentTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();

    // 2026-11-23 Pazartesi, isletme saati +03:00.
    private static readonly DateTime TargetDateLocal = new(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ReferenceUtcNow = new(2026, 11, 22, 20, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task AssigningService_ShouldMakeEmployeeEligibleForSlots()
    {
        var (service, employee, business) = CreateScenario();
        var links = new FakeRepository<EmployeeService>();

        var assign = new AssignEmployeesToServiceCommandHandler(
            new FakeRepository<Service>(new[] { service }),
            new FakeRepository<Employee>(new[] { employee }),
            links,
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var assignResult = await assign.Handle(
            new AssignEmployeesToServiceCommand
            {
                ServiceId = service.Id,
                EmployeeIds = new List<Guid> { employee.Id }
            },
            CancellationToken.None);

        Assert.True(assignResult.IsSuccess);
        Assert.Single(links.Items);

        var slots = await GetAvailableSlots(service, employee, business);
        Assert.True(slots.IsSuccess);
        Assert.NotEmpty(slots.Value!);
    }

    [Fact]
    public async Task RemovingService_ShouldBlockNewAppointments()
    {
        var (service, employee, business) = CreateScenario();
        var link = new EmployeeService(employee.Id, service.Id);
        employee.AddService(link);

        var links = new FakeRepository<EmployeeService>(new[] { link });
        var remove = new RemoveEmployeeFromServiceCommandHandler(
            new FakeRepository<Service>(new[] { service }),
            new FakeRepository<Employee>(new[] { employee }),
            links,
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var removeResult = await remove.Handle(
            new RemoveEmployeeFromServiceCommand
            {
                ServiceId = service.Id,
                EmployeeId = employee.Id
            },
            CancellationToken.None);

        Assert.True(removeResult.IsSuccess);
        Assert.Empty(links.Items);
        Assert.False(employee.CanProvideService(service.Id));

        var slots = await GetAvailableSlots(service, employee, business);
        Assert.True(slots.IsFailure);
        Assert.Equal("Çalışan bu hizmeti veremiyor.", slots.Error!.Message);
    }

    [Fact]
    public async Task UpdatingOneEmployeeServices_ShouldNotChangeOtherEmployees()
    {
        var (service1, employeeA, business) = CreateScenario();
        var service2 = TestData.NewService(BusinessId, Guid.NewGuid(), 30);
        var employeeB = CreateEmployee();

        var linkA = new EmployeeService(employeeA.Id, service1.Id);
        employeeA.AddService(linkA);

        var linkB = new EmployeeService(employeeB.Id, service1.Id);
        employeeB.AddService(linkB);

        var links = new FakeRepository<EmployeeService>(new[] { linkA, linkB });

        var update = new UpdateEmployeeServicesCommandHandler(
            new FakeRepository<Employee>(new[] { employeeA, employeeB }),
            new FakeRepository<Service>(new[] { service1, service2 }),
            links,
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var result = await update.Handle(
            new UpdateEmployeeServicesCommand
            {
                EmployeeId = employeeA.Id,
                ServiceIds = new List<Guid> { service2.Id }
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(employeeA.CanProvideService(service2.Id));
        Assert.False(employeeA.CanProvideService(service1.Id));

        // Diger calisanin bagi hem domain koleksiyonunda hem depoda korunur.
        Assert.True(employeeB.CanProvideService(service1.Id));
        Assert.Contains(links.Items, l => l.Id == linkB.Id);
    }

    [Fact]
    public async Task AssigningAcrossBusinesses_ShouldFail()
    {
        var (service, _, business) = CreateScenario();
        var otherBusinessId = Guid.NewGuid();
        var foreignEmployee = TestData.NewEmployee(otherBusinessId);

        var links = new FakeRepository<EmployeeService>();
        var assign = new AssignEmployeesToServiceCommandHandler(
            new FakeRepository<Service>(new[] { service }),
            new FakeRepository<Employee>(new[] { foreignEmployee }),
            links,
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var result = await assign.Handle(
            new AssignEmployeesToServiceCommand
            {
                ServiceId = service.Id,
                EmployeeIds = new List<Guid> { foreignEmployee.Id }
            },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BUSINESS_RULE_VIOLATION", result.Error!.Code);
        Assert.Empty(links.Items);
    }

    [Fact]
    public async Task AssigningSamePairTwice_ShouldBeIdempotent()
    {
        var (service, employee, business) = CreateScenario();
        var links = new FakeRepository<EmployeeService>();

        var assign = new AssignEmployeesToServiceCommandHandler(
            new FakeRepository<Service>(new[] { service }),
            new FakeRepository<Employee>(new[] { employee }),
            links,
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var command = new AssignEmployeesToServiceCommand
        {
            ServiceId = service.Id,
            EmployeeIds = new List<Guid> { employee.Id }
        };

        var first = await assign.Handle(command, CancellationToken.None);
        var second = await assign.Handle(command, CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Single(links.Items);
    }

    [Fact]
    public async Task NormalEmployee_CannotChangeAnotherEmployeesServices()
    {
        var (service, employeeA, business) = CreateScenario();
        var employeeB = CreateEmployee();
        var callerUserId = Guid.NewGuid();
        employeeB.LinkToUser(TestData.NewUser(callerUserId));

        var links = new FakeRepository<EmployeeService>();
        var update = new UpdateEmployeeServicesCommandHandler(
            new FakeRepository<Employee>(new[] { employeeA, employeeB }),
            new FakeRepository<Service>(new[] { service }),
            links,
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(callerUserId));

        var result = await update.Handle(
            new UpdateEmployeeServicesCommand
            {
                EmployeeId = employeeA.Id,
                ServiceIds = new List<Guid> { service.Id }
            },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
        Assert.Empty(links.Items);
    }

    private static (Service Service, Employee Employee, Business Business) CreateScenario()
    {
        var business = TestData.NewBusiness(OwnerId, BusinessId);
        TestData.AddBusinessWorkingHour(
            business, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));

        var employee = CreateEmployee();
        var service = TestData.NewService(BusinessId, Guid.NewGuid(), 30);

        return (service, employee, business);
    }

    private static Employee CreateEmployee()
    {
        var employee = TestData.NewEmployee(BusinessId);
        TestData.AddEmployeeWorkingHour(
            employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
        return employee;
    }

    private static Task<Rezervise.Application.Common.Results.Result<List<Rezervise.Application.Common.DTOs.AvailableSlotDto>>>
        GetAvailableSlots(Service service, Employee employee, Business business)
    {
        var clock = new StubDateTimeService(ReferenceUtcNow);
        var handler = new GetAvailableSlotsQueryHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Service>(new[] { service }),
            new FakeRepository<Appointment>(),
            new FakeRepository<EmployeeSpecialWorkingHour>(),
            clock);

        return handler.Handle(
            new GetAvailableSlotsQuery
            {
                BusinessId = business.Id,
                EmployeeId = employee.Id,
                ServiceId = service.Id,
                Date = TargetDateLocal
            },
            CancellationToken.None);
    }
}
