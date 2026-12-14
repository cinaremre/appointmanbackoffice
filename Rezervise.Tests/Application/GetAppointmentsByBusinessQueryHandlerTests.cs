using Rezervise.Application.Features.Appointments.Queries.GetAppointmentById;
using Rezervise.Application.Features.Appointments.Queries.GetAppointmentsByBusiness;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// İşletmenin randevu listesi: userFullName ve serviceName (ayrıca employeeFullName)
/// navigasyonlar yüklendiği için dolu gelmeli; liste detay endpoint'i kadar dolu olmalı.
/// </summary>
public class GetAppointmentsByBusinessQueryHandlerTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid ServiceId = Guid.NewGuid();
    private static readonly Guid EmployeeId = Guid.NewGuid();

    [Fact]
    public async Task Handle_ShouldFillUserFullNameAndServiceName()
    {
        var user = NewUser("Ahmet", "Çelik");
        var service = TestData.NewService(BusinessId, ServiceId, 30);
        service.SetName("Saç Kesimi");
        var employee = TestData.NewEmployee(BusinessId, EmployeeId);
        employee.SetTitle("Usta Berber");

        var appointment = TestData.NewAppointment(
            Guid.NewGuid(), CustomerId, BusinessId, ServiceId, EmployeeId,
            new DateTime(2026, 12, 21, 6, 0, 0, DateTimeKind.Utc));
        NavigationSetter.LinkAppointment(appointment, NewBusiness(), employee);
        NavigationSetter.SetService(appointment, service);
        NavigationSetter.SetUser(appointment, user);

        var sut = CreateSut(new[] { appointment });

        var result = await sut.Handle(NewQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal("Ahmet Çelik", dto.UserFullName);
        Assert.Equal("Saç Kesimi", dto.ServiceName);
        Assert.Equal(employee.GetFullName(), dto.EmployeeFullName);
        Assert.Equal("Usta Berber", dto.EmployeeTitle);
    }

    [Fact]
    public async Task Handle_ShouldFilterBeforePaging_AndMatchDetailEmployeeId()
    {
        var start = DateTime.UtcNow.Date.AddDays(1);
        var other = TestData.NewAppointment(Guid.NewGuid(), CustomerId, BusinessId, ServiceId, Guid.NewGuid(), start);
        var selected = TestData.NewAppointment(Guid.NewGuid(), CustomerId, BusinessId, ServiceId, EmployeeId, start.AddHours(1));
        var appointments = new[] { other, selected };
        var list = CreateSut(appointments);
        var query = NewQuery();

        foreach (var emptyFilter in new Guid?[] { null, Guid.Empty })
        {
            query.EmployeeId = emptyFilter;
            var all = await list.Handle(query, CancellationToken.None);
            Assert.True(all.IsSuccess);
            Assert.Equal(new[] { other.EmployeeId, selected.EmployeeId }, all.Value!.Select(row => row.EmployeeId));
        }

        query.EmployeeId = EmployeeId;
        query.PageSize = 1;
        var filtered = await list.Handle(query, CancellationToken.None);
        Assert.True(filtered.IsSuccess);
        var row = Assert.Single(filtered.Value!);
        Assert.Equal(selected.Id, row.Id);

        var details = new GetAppointmentByIdQueryHandler(
            new FakeRepository<Appointment>(appointments),
            new FakeRepository<Employee>(Array.Empty<Employee>()),
            TestCurrentUserService.For(CustomerId));
        var detail = await details.Handle(new GetAppointmentByIdQuery { AppointmentId = row.Id }, CancellationToken.None);
        Assert.True(detail.IsSuccess);
        Assert.Equal(selected.EmployeeId, row.EmployeeId);
        Assert.Equal(detail.Value!.EmployeeId, row.EmployeeId);

        query.PageNumber = 2;
        var nextPage = await list.Handle(query, CancellationToken.None);
        Assert.True(nextPage.IsSuccess);
        Assert.Empty(nextPage.Value!);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerIsNotBusinessOwner()
    {
        var appointment = TestData.NewAppointment(
            Guid.NewGuid(), CustomerId, BusinessId, ServiceId, EmployeeId,
            new DateTime(2026, 12, 21, 6, 0, 0, DateTimeKind.Utc));

        // Başka bir kullanıcı (owner değil) sorgu yaptığında liste görünmemeli.
        var sut = CreateSut(new[] { appointment }, userId: Guid.NewGuid());

        var result = await sut.Handle(NewQuery(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    private static GetAppointmentsByBusinessQuery NewQuery() => new()
    {
        BusinessId = BusinessId,
        PageNumber = 1,
        PageSize = 10
    };

    private static GetAppointmentsByBusinessQueryHandler CreateSut(
        IEnumerable<Appointment> appointments,
        Guid? userId = null)
    {
        var business = NewBusiness();
        var caller = TestCurrentUserService.For(userId ?? OwnerId);

        return new GetAppointmentsByBusinessQueryHandler(
            new FakeRepository<Appointment>(appointments),
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<Employee>(Array.Empty<Employee>()),
            caller);
    }

    private static Business NewBusiness()
        => TestData.NewBusiness(OwnerId, BusinessId);

    private static User NewUser(string firstName, string lastName)
    {
        var user = new User(
            CustomerId, firstName, lastName,
            new Rezervise.Domain.ValueObjects.Email($"user-{Guid.NewGuid():N}@test.com"),
            new Rezervise.Domain.ValueObjects.PhoneNumber($"+90555{Random.Shared.Next(10_000_000, 99_999_999)}"),
            EnumUserRole.Customer);
        return user;
    }
}
