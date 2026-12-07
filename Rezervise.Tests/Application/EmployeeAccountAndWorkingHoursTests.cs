using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Features.Appointments.Queries.GetAvailableSlots;
using Rezervise.Application.Features.Businesses.Commands.CreateBusiness;
using Rezervise.Application.Features.Employees.Commands.CreateEmployee;
using Rezervise.Application.Features.Employees.Commands.LinkEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.RemoveEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeAccount;
using Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeAccount;
using Rezervise.Application.Features.Employees.Queries.GetEmployeeWorkingHours;
using Rezervise.Application.Features.Users.Commands.Login;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.ValueObjects;
using Rezervise.Tests.Fakes;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Rezervise.Tests.Application;

/// <summary>
/// Çalışan hesabı, sahibin otomatik çalışan olarak eklenmesi ve çalışan bazlı
/// çalışma saatleri yönetimi.
/// </summary>
public class EmployeeAccountAndWorkingHoursTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid BusinessId = Guid.NewGuid();

    private static Business NewBusiness(Guid? id = null)
    {
        var business = TestData.NewBusiness(OwnerId, id ?? BusinessId);
        return business;
    }

    private static User NewOwner() => TestData.NewUser(OwnerId, EnumUserRole.BusinessOwner);

    private static CreateBusinessCommand NewCreateBusinessCommand()
        => new()
        {
            Name = "Afyon Güzellik",
            BusinessType = EnumBusinessType.Barber,
            Address = new Address(3, 35, "Test Sokak", "03000"),
            PhoneNumber = new PhoneNumber("+905550000000"),
            Email = new Email("afyon@test.com"),
            OwnerId = OwnerId
        };

    // ===== İşletme oluşturma → sahibin otomatik çalışan olması =====

    [Fact]
    public async Task CreateBusiness_ShouldAddOwnerAsEmployee_AndCopyBusinessHoursByDefault()
    {
        var owner = NewOwner();
        var businessRepo = new FakeRepository<Business>();
        var handler = new CreateBusinessCommandHandler(
            businessRepo,
            new FakeRepository<User>(new[] { owner }),
            new FakeRepository<BusinessCategory>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var command = NewCreateBusinessCommand();
        command.WorkingHours = new List<WorkingHourInput>
        {
            new() { DayOfWeek = DayOfWeek.Monday, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(18) }
        };

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var business = Assert.Single(businessRepo.Items);

        // Sahip otomatik çalışan olarak eklenir ve kullanıcıya bağlanır.
        var ownerEmployee = Assert.Single(business.Employees);
        Assert.Equal(OwnerId, ownerEmployee.UserId);

        // Sahiplik ile çalışan rolü bağımsızdır: kullanıcı işletme admini olarak kalır.
        Assert.Equal(EnumUserRole.BusinessOwner, owner.Role);

        // Varsayılan: işletme çalışma saatleri sahibin çalışma saati olur.
        var ownerHour = Assert.Single(ownerEmployee.WorkingHours);
        Assert.Equal(DayOfWeek.Monday, ownerHour.DayOfWeek);
        Assert.Equal(TimeSpan.FromHours(9), ownerHour.StartTime);
    }

    [Fact]
    public async Task CreateBusiness_WhenOwnerWorksWithBusinessHoursFalse_ShouldNotCreateOwnerWorkingHours()
    {
        var owner = NewOwner();
        var businessRepo = new FakeRepository<Business>();
        var handler = new CreateBusinessCommandHandler(
            businessRepo,
            new FakeRepository<User>(new[] { owner }),
            new FakeRepository<BusinessCategory>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var command = NewCreateBusinessCommand();
        command.WorkingHours = new List<WorkingHourInput>
        {
            new() { DayOfWeek = DayOfWeek.Monday, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(18) }
        };
        command.OwnerWorksWithBusinessHours = false;

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var business = Assert.Single(businessRepo.Items);
        var ownerEmployee = Assert.Single(business.Employees);
        Assert.Equal(OwnerId, ownerEmployee.UserId);
        Assert.Empty(ownerEmployee.WorkingHours);
        Assert.False(ownerEmployee.IsAvailableForBooking);
    }

    // ===== Çalışan + hesap oluşturma =====

    private static CreateEmployeeCommandHandler CreateEmployeeHandler(
        FakeRepository<Employee> employeeRepo,
        FakeRepository<Business> businessRepo,
        FakeRepository<User> userRepo)
        => new(employeeRepo, businessRepo, userRepo, new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

    [Fact]
    public async Task CreateEmployee_WithAccount_ShouldCreateUserAndLink()
    {
        var business = NewBusiness();
        var employeeRepo = new FakeRepository<Employee>();
        var userRepo = new FakeRepository<User>();

        var handler = CreateEmployeeHandler(employeeRepo, new FakeRepository<Business>(new[] { business }), userRepo);

        var result = await handler.Handle(
            new CreateEmployeeCommand
            {
                FirstName = "Ayşe",
                LastName = "Yılmaz",
                PhoneNumber = "+905550000011",
                Email = "ayse@test.com",
                BusinessId = BusinessId,
                OwnerId = OwnerId,
                CreateAccount = true,
                AccountEmail = "ayse@test.com",
                Password = "secret123"
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var employee = Assert.Single(employeeRepo.Items);
        Assert.NotNull(employee.UserId);

        var user = Assert.Single(userRepo.Items);
        Assert.Equal(EnumUserRole.Employee, user.Role);
        Assert.True(user.IsEmailVerified);
        Assert.True(user.IsPhoneVerified);
        Assert.Equal(employee.UserId, user.Id);
    }

    [Fact]
    public async Task CreateEmployee_WithoutAccount_ThenLinkAccount()
    {
        var business = NewBusiness();
        var employeeRepo = new FakeRepository<Employee>();
        var userRepo = new FakeRepository<User>();

        var createHandler = CreateEmployeeHandler(employeeRepo, new FakeRepository<Business>(new[] { business }), userRepo);

        var createResult = await createHandler.Handle(
            new CreateEmployeeCommand
            {
                FirstName = "Mehmet",
                LastName = "Demir",
                PhoneNumber = "+905550000012",
                BusinessId = BusinessId,
                OwnerId = OwnerId
            },
            CancellationToken.None);

        Assert.True(createResult.IsSuccess);
        var employee = Assert.Single(employeeRepo.Items);
        Assert.Null(employee.UserId);
        Assert.Empty(userRepo.Items);

        // Sonradan hesap ekle
        var linkHandler = new LinkEmployeeAccountCommandHandler(
            employeeRepo,
            new FakeRepository<Business>(new[] { business }),
            userRepo,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var linkResult = await linkHandler.Handle(
            new LinkEmployeeAccountCommand
            {
                EmployeeId = employee.Id,
                OwnerId = OwnerId,
                Email = "mehmet@test.com",
                Password = "secret123"
            },
            CancellationToken.None);

        Assert.True(linkResult.IsSuccess);
        Assert.NotNull(employee.UserId);
        Assert.Single(userRepo.Items);
    }

    [Fact]
    public async Task CreateEmployee_ShouldCopyBusinessHours_WhenNoWorkingHoursProvided()
    {
        var business = NewBusiness();
        TestData.AddBusinessWorkingHour(business, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));

        var employeeRepo = new FakeRepository<Employee>();
        var handler = CreateEmployeeHandler(employeeRepo, new FakeRepository<Business>(new[] { business }), new FakeRepository<User>());

        var result = await handler.Handle(
            new CreateEmployeeCommand
            {
                FirstName = "Ali",
                LastName = "Kaya",
                PhoneNumber = "+905550000013",
                BusinessId = BusinessId,
                OwnerId = OwnerId
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var employee = Assert.Single(employeeRepo.Items);
        var hour = Assert.Single(employee.WorkingHours);
        Assert.Equal(DayOfWeek.Monday, hour.DayOfWeek);
        Assert.Equal(TimeSpan.FromHours(9), hour.StartTime);
    }

    // ===== Çalışan bazlı çalışma saatleri görüntüleme/düzenleme =====

    private static Employee NewEmployeeLinked(Guid userId)
    {
        var employee = TestData.NewEmployee(BusinessId);
        var user = TestData.NewUser(userId);
        employee.LinkToUser(user);
        return employee;
    }

    [Fact]
    public async Task GetEmployeeWorkingHours_ManagerCanViewAnyEmployee()
    {
        var business = NewBusiness();
        var employee = TestData.NewEmployee(BusinessId);
        TestData.AddEmployeeWorkingHour(employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(17));

        var handler = new GetEmployeeWorkingHoursQueryHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new GetEmployeeWorkingHoursQuery { EmployeeId = employee.Id }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
    }

    [Fact]
    public async Task GetEmployeeWorkingHours_EmployeeCanViewOwn()
    {
        var business = NewBusiness();
        var selfId = Guid.NewGuid();
        var employee = NewEmployeeLinked(selfId);
        TestData.AddEmployeeWorkingHour(employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(17));

        var handler = new GetEmployeeWorkingHoursQueryHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            TestCurrentUserService.For(selfId, "Employee"));

        var result = await handler.Handle(
            new GetEmployeeWorkingHoursQuery { EmployeeId = employee.Id }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
    }

    [Fact]
    public async Task GetEmployeeWorkingHours_OtherEmployeeIsDenied()
    {
        var business = NewBusiness();
        var employee = TestData.NewEmployee(BusinessId);
        TestData.AddEmployeeWorkingHour(employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(17));

        var handler = new GetEmployeeWorkingHoursQueryHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            TestCurrentUserService.For(Guid.NewGuid(), "Employee"));

        var result = await handler.Handle(
            new GetEmployeeWorkingHoursQuery { EmployeeId = employee.Id }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UNAUTHORIZED", result.Error!.Code);
    }

    [Fact]
    public async Task UpdateEmployeeWorkingHours_ManagerReplacesHours()
    {
        var business = NewBusiness();
        var employee = TestData.NewEmployee(BusinessId);
        TestData.AddEmployeeWorkingHour(employee, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));

        var workingHourRepo = new FakeRepository<EmployeeWorkingHour>(employee.WorkingHours);
        var handler = new UpdateEmployeeWorkingHoursCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            workingHourRepo,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new UpdateEmployeeWorkingHoursCommand
            {
                EmployeeId = employee.Id,
                OwnerId = OwnerId,
                WorkingHours = new List<EmployeeWorkingHourInput>
                {
                    new() { DayOfWeek = DayOfWeek.Tuesday, StartTime = TimeSpan.FromHours(10), EndTime = TimeSpan.FromHours(16) }
                }
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var hour = Assert.Single(employee.WorkingHours);
        Assert.Equal(DayOfWeek.Tuesday, hour.DayOfWeek);
        Assert.Equal(TimeSpan.FromHours(10), hour.StartTime);
    }

    [Fact]
    public async Task UpdateEmployeeWorkingHours_NonManagerIsDenied()
    {        var business = NewBusiness();
        var employee = TestData.NewEmployee(BusinessId);

        var handler = new UpdateEmployeeWorkingHoursCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<EmployeeWorkingHour>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(Guid.NewGuid(), "Employee"));

        var result = await handler.Handle(
            new UpdateEmployeeWorkingHoursCommand
            {
                EmployeeId = employee.Id,
                OwnerId = Guid.NewGuid(),
                WorkingHours = new List<EmployeeWorkingHourInput>
                {
                    new() { DayOfWeek = DayOfWeek.Monday, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(18) }
                }
            },
            CancellationToken.None);

        // Yetki reddi 403 olarak doner (kimlik dogrulama basarili, izin yok).
        Assert.True(result.IsFailure);
        Assert.Equal("FORBIDDEN", result.Error!.Code);
    }

    // ===== Randevu müsaitliği çalışanın kendi çalışma saatini esas alır =====

    [Fact]
    public async Task GetAvailableSlots_ShouldUseEmployeeHours_NotBusinessHours()
    {
        // İşletme 09:00-18:00, çalışan 10:00-14:00: slotlar çalışanın mesaisine göre üretilir.
        var serviceId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        var business = TestData.NewBusiness(OwnerId, BusinessId);
        TestData.AddBusinessWorkingHour(business, DayOfWeek.Monday, TimeSpan.FromHours(9), TimeSpan.FromHours(18));

        var employee = TestData.NewEmployee(BusinessId, employeeId);
        TestData.AddEmployeeService(employee, serviceId);
        TestData.AddEmployeeWorkingHour(employee, DayOfWeek.Monday, TimeSpan.FromHours(10), TimeSpan.FromHours(14));

        var service = TestData.NewService(BusinessId, serviceId, 30);

        var clock = new StubDateTimeService(new DateTime(2026, 11, 22, 20, 0, 0, DateTimeKind.Utc));

        var handler = new GetAvailableSlotsQueryHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Service>(new[] { service }),
            new FakeRepository<Appointment>(),
            new FakeRepository<EmployeeSpecialWorkingHour>(),
            clock);

        var result = await handler.Handle(
            new GetAvailableSlotsQuery
            {
                BusinessId = BusinessId,
                EmployeeId = employeeId,
                ServiceId = serviceId,
                Date = new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc)
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotEmpty(result.Value!);

        // İlk slot çalışanın başlangıcı olan 10:00 (yerel) = 07:00 UTC olmalı.
        Assert.Equal(new DateTime(2026, 11, 23, 7, 0, 0, DateTimeKind.Utc), result.Value![0].StartTime);
        // Son slot 14:00 bitişinden 30 dk önce başlar: 13:30 yerel = 10:30 UTC.
        Assert.Equal(new DateTime(2026, 11, 23, 10, 30, 0, DateTimeKind.Utc), result.Value![^1].StartTime);
    }

    // ===== Çalışan hesabı görüntüleme/güncelleme/kaldırma =====

    private static Employee NewLinkedEmployee(User user, Business business)
    {
        var employee = TestData.NewEmployee(business.Id);
        employee.LinkToUser(user);
        return employee;
    }

    [Fact]
    public async Task GetEmployeeAccount_ShouldReturnLinkedStatus()
    {
        var business = NewBusiness();
        var user = TestData.NewUser(Guid.NewGuid(), EnumUserRole.Employee);
        var employee = NewLinkedEmployee(user, business);

        var handler = new GetEmployeeAccountQueryHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<User>(new[] { user }),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new GetEmployeeAccountQuery { EmployeeId = employee.Id }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.IsLinked);
        Assert.Equal(user.Id, result.Value.UserId);
        Assert.Equal(EnumUserRole.Employee, result.Value.Role);
    }

    [Fact]
    public async Task GetEmployeeAccount_ShouldReturnUnlinkedStatus()
    {
        var business = NewBusiness();
        var employee = TestData.NewEmployee(business.Id);

        var handler = new GetEmployeeAccountQueryHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<User>(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new GetEmployeeAccountQuery { EmployeeId = employee.Id }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.IsLinked);
        Assert.Null(result.Value.UserId);
    }

    [Fact]
    public async Task UpdateEmployeeAccount_ShouldUpdateEmailAndPassword()
    {
        var business = NewBusiness();
        var user = TestData.NewUser(Guid.NewGuid(), EnumUserRole.Employee);
        var employee = NewLinkedEmployee(user, business);
        var oldHash = user.PasswordHash;

        var handler = new UpdateEmployeeAccountCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<User>(new[] { user }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new UpdateEmployeeAccountCommand
            {
                EmployeeId = employee.Id,
                OwnerId = OwnerId,
                Email = "yeni@test.com",
                Password = "yenisifre123"
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("yeni@test.com", user.Email);
        Assert.NotEqual(oldHash, user.PasswordHash);
        Assert.True(BCryptNet.Verify("yenisifre123", user.PasswordHash));
    }

    [Fact]
    public async Task RemoveEmployeeAccount_ShouldUnlinkAndDeactivate_ButKeepEmployee()
    {
        var business = NewBusiness();
        var user = TestData.NewUser(Guid.NewGuid(), EnumUserRole.Employee);
        var employee = NewLinkedEmployee(user, business);

        var employeeRepo = new FakeRepository<Employee>(new[] { employee });
        var handler = new RemoveEmployeeAccountCommandHandler(
            employeeRepo,
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<User>(new[] { user }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new RemoveEmployeeAccountCommand { EmployeeId = employee.Id, OwnerId = OwnerId },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(employee.UserId);
        Assert.Equal(EnumAccountStatus.Inactive, user.AccountStatus);
        // Çalışan kaydı silinmez.
        Assert.Contains(employee, employeeRepo.Items);
    }

    [Fact]
    public async Task RemoveEmployeeAccount_ShouldRejectBusinessOwnerAccount()
    {
        var business = NewBusiness();
        // Sahibin kendi çalışan kaydı, sahibin kullanıcısına bağlı.
        var ownerUser = TestData.NewUser(OwnerId, EnumUserRole.BusinessOwner);
        var employee = NewLinkedEmployee(ownerUser, business);

        var handler = new RemoveEmployeeAccountCommandHandler(
            new FakeRepository<Employee>(new[] { employee }),
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<User>(new[] { ownerUser }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new RemoveEmployeeAccountCommand { EmployeeId = employee.Id, OwnerId = OwnerId },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CONFLICT", result.Error!.Code);
        Assert.NotNull(employee.UserId);
    }

    [Fact]
    public async Task Login_ShouldRejectDeactivatedAccount()
    {
        var user = TestData.NewUser(Guid.NewGuid(), EnumUserRole.Employee);
        user.SetPasswordHash(BCryptNet.HashPassword("Passw0rd!23"));
        user.VerifyPhone();
        user.DeactivateAccount();

        var handler = new LoginCommandHandler(
            new FakeRepository<User>(new[] { user }),
            new FakeRepository<Business>(),
            new FakeUnitOfWork(),
            new FakeTokenService(),
            new RezerviseMetrics());

        var result = await handler.Handle(
            new LoginCommand { Email = user.Email!, Password = "Passw0rd!23" },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Contains("AccountDisabled", result.Error!.Message);
    }
}
