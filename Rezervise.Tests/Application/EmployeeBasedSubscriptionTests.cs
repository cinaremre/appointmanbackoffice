using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Features.Businesses.Commands.CreateBusiness;
using Rezervise.Application.Features.Employees.Commands.ActivateEmployee;
using Rezervise.Application.Features.Employees.Commands.CreateEmployee;
using Rezervise.Application.Features.Employees.Commands.DeactivateEmployee;
using Rezervise.Application.Features.Subscriptions.Commands.ChangeSubscriptionPlan;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.ValueObjects;
using Rezervise.Infrastructure.Services;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Personel sayısına dayalı abonelik modeli: paket limiti, personel yaşam
/// döngüsü, işletme oluşturmada paket seçimi ve üst/alt paket geçişleri.
/// </summary>
public class EmployeeBasedSubscriptionTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 3, 10, 9, 0, 0, DateTimeKind.Utc);

    private sealed class FakePaymentProvider : IPaymentProvider
    {
        public string Name => "Masterpass";
        public bool IsConfigured { get; init; } = true;

        public PaymentProviderResult ChargeResult { get; init; } = PaymentProviderResult.Success("tx-1");
        public PaymentProviderResult RefundResult { get; init; } = PaymentProviderResult.Success("rf-1");

        public List<PaymentChargeRequest> Charges { get; } = new();
        public List<PaymentRefundRequest> Refunds { get; } = new();

        public Task<PaymentProviderResult> ChargeAsync(
            PaymentChargeRequest request,
            CancellationToken cancellationToken = default)
        {
            Charges.Add(request);
            return Task.FromResult(ChargeResult);
        }

        public Task<PaymentProviderResult> RefundAsync(
            PaymentRefundRequest request,
            CancellationToken cancellationToken = default)
        {
            Refunds.Add(request);
            return Task.FromResult(RefundResult);
        }
    }

    private static SubscriptionPricingService NewPricing(
        FakeRepository<SubscriptionPlanPrice> prices,
        FakeRepository<BusinessSubscription> subscriptions,
        FakeRepository<SubscriptionPlan> plans,
        FakeRepository<Employee> employees,
        FakeRepository<SystemSetting>? settings = null)
        => new(prices, settings ?? new FakeRepository<SystemSetting>(), subscriptions, plans, employees);

    private static Business NewBusiness(Guid? id = null)
        => TestData.NewBusiness(OwnerId, id ?? BusinessId);

    private static BusinessSubscription NewActiveSubscription(
        Guid planId,
        EnumBillingPeriod period,
        DateTime start,
        DateTime end)
    {
        var subscription = new BusinessSubscription(BusinessId, planId, start, end, period);
        subscription.Activate(start, end);
        return subscription;
    }

    private static CreateEmployeeCommand NewEmployeeCommand(
        Guid businessId,
        string firstName = "Yeni",
        string lastName = "Personel",
        string phone = "+905550000099")
        => new()
        {
            FirstName = firstName,
            LastName = lastName,
            PhoneNumber = phone,
            BusinessId = businessId,
            OwnerId = OwnerId
        };

    // ===== Personel limiti =====

    [Fact]
    public async Task CreateEmployee_WhenPlanLimitReached_ShouldReturnLimitError()
    {
        var business = NewBusiness();
        var plan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 1);
        var subscription = NewActiveSubscription(
            plan.Id, EnumBillingPeriod.Monthly, Now.AddDays(-1), Now.AddDays(29));

        var employees = new FakeRepository<Employee>(new[] { TestData.NewEmployee(BusinessId) });
        var subscriptions = new FakeRepository<BusinessSubscription>(new[] { subscription });
        var plans = new FakeRepository<SubscriptionPlan>(new[] { plan });

        var handler = new CreateEmployeeCommandHandler(
            employees,
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<User>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            NewPricing(new FakeRepository<SubscriptionPlanPrice>(), subscriptions, plans, employees),
            new StubDateTimeService(Now));

        var result = await handler.Handle(NewEmployeeCommand(BusinessId), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("EMPLOYEE_LIMIT_EXCEEDED", result.Error!.Code);
        Assert.Single(employees.Items);
    }

    [Fact]
    public async Task CreateEmployee_AfterEmployeeLeaves_ShouldAllowReplacement()
    {
        var business = NewBusiness();
        var plan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 2);
        var subscription = NewActiveSubscription(
            plan.Id, EnumBillingPeriod.Monthly, Now.AddDays(-1), Now.AddDays(29));

        var first = TestData.NewEmployee(BusinessId);
        var second = TestData.NewEmployee(BusinessId);
        var employees = new FakeRepository<Employee>(new[] { first, second });
        var subscriptions = new FakeRepository<BusinessSubscription>(new[] { subscription });
        var plans = new FakeRepository<SubscriptionPlan>(new[] { plan });

        var handler = new CreateEmployeeCommandHandler(
            employees,
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<User>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            NewPricing(new FakeRepository<SubscriptionPlanPrice>(), subscriptions, plans, employees),
            new StubDateTimeService(Now));

        var blocked = await handler.Handle(NewEmployeeCommand(BusinessId), CancellationToken.None);
        Assert.Equal("EMPLOYEE_LIMIT_EXCEEDED", blocked.Error!.Code);

        // Personel ayrıldığında limit serbest kalır ve yerine yeni kayıt açılır.
        first.Deactivate("Ayrıldı");

        var allowed = await handler.Handle(NewEmployeeCommand(BusinessId), CancellationToken.None);

        Assert.True(allowed.IsSuccess, allowed.Error?.Message);
        Assert.Equal(3, employees.Items.Count);
        Assert.Equal(2, employees.Items.Count(e => e.IsActive));
    }

    // ===== Personel yaşam döngüsü =====

    [Fact]
    public async Task ActivateEmployee_WhenEmployeeHasLeft_ShouldBeRejected()
    {
        var business = NewBusiness();
        var employee = TestData.NewEmployee(BusinessId);
        employee.Deactivate("Ayrıldı");
        var employees = new FakeRepository<Employee>(new[] { employee });

        var handler = new ActivateEmployeeCommandHandler(
            employees,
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

    [Fact]
    public async Task Rehire_WithSameNameAndPhone_ShouldCreateNewEmployeeRecord()
    {
        var business = NewBusiness();
        var previous = TestData.NewEmployee(BusinessId);
        previous.Deactivate("Ayrıldı");

        var employees = new FakeRepository<Employee>(new[] { previous });

        var handler = new CreateEmployeeCommandHandler(
            employees,
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<User>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(NewEmployeeCommand(
            BusinessId,
            previous.FirstName,
            previous.LastName,
            previous.PhoneNumber.Value), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.NotEqual(previous.Id, result.Value);
        Assert.Equal(2, employees.Items.Count);

        var rehired = employees.Items.Single(e => e.Id == result.Value);
        Assert.True(rehired.IsActive);
        Assert.Null(rehired.DeactivatedAt);
        Assert.Equal(previous.PhoneNumber.Value, rehired.PhoneNumber.Value);
    }

    [Fact]
    public async Task Employee_CanBeHiredByAnotherBusiness_WithSamePhoneNumber()
    {
        var otherBusinessId = Guid.NewGuid();
        var employeeOfFirstBusiness = TestData.NewEmployee(BusinessId);

        var employees = new FakeRepository<Employee>(new[] { employeeOfFirstBusiness });

        var handler = new CreateEmployeeCommandHandler(
            employees,
            new FakeRepository<Business>(new[] { NewBusiness(otherBusinessId) }),
            new FakeRepository<User>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(NewEmployeeCommand(
            otherBusinessId,
            "Test",
            "Calisan",
            employeeOfFirstBusiness.PhoneNumber.Value), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var newEmployee = employees.Items.Single(e => e.Id == result.Value);
        Assert.Equal(otherBusinessId, newEmployee.BusinessId);
    }

    // ===== Pasifleştirmede alt paket önerisi =====

    [Fact]
    public async Task DeactivateEmployee_ShouldSuggestLowerPlan_WhenCapacityIsFreed()
    {
        var business = NewBusiness();
        var currentPlan = new SubscriptionPlan("Kurumsal", 500m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 5);
        var lowerPlan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 3);

        var subscription = NewActiveSubscription(
            currentPlan.Id, EnumBillingPeriod.Monthly, Now.AddDays(-10), Now.AddDays(20));

        var employees = new FakeRepository<Employee>(new[]
        {
            TestData.NewEmployee(BusinessId),
            TestData.NewEmployee(BusinessId),
            TestData.NewEmployee(BusinessId)
        });

        var target = employees.Items[0];

        var prices = new FakeRepository<SubscriptionPlanPrice>(new[]
        {
            new SubscriptionPlanPrice(lowerPlan.Id, EnumBillingPeriod.Monthly, 100m, 20m, Now.AddDays(-1)),
            new SubscriptionPlanPrice(lowerPlan.Id, EnumBillingPeriod.Yearly, 1000m, 20m, Now.AddDays(-1))
        });

        var subscriptions = new FakeRepository<BusinessSubscription>(new[] { subscription });
        var plans = new FakeRepository<SubscriptionPlan>(new[] { currentPlan, lowerPlan });

        var handler = new DeactivateEmployeeCommandHandler(
            employees,
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            NewPricing(prices, subscriptions, plans, employees),
            plans,
            new StubDateTimeService(Now));

        var result = await handler.Handle(new DeactivateEmployeeCommand
        {
            EmployeeId = target.Id,
            BusinessId = BusinessId,
            OwnerId = OwnerId,
            Reason = "Ayrıldı"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var value = result.Value!;
        Assert.Equal(2, value.ActiveEmployeeCount);
        Assert.Equal(5, value.PlanMaxEmployeeCount);
        Assert.True(value.DowngradeSuggested);
        Assert.NotNull(value.SuggestedPlan);
        Assert.Equal(lowerPlan.Id, value.SuggestedPlan!.PlanId);
        Assert.Equal(3, value.SuggestedPlan.MaxEmployeeCount);
        Assert.Equal(120m, value.SuggestedPlan.MonthlyGrossAmount);
        Assert.Equal(1200m, value.SuggestedPlan.YearlyGrossAmount);
    }

    // ===== İşletme oluşturmada paket seçimi =====

    [Fact]
    public async Task CreateBusiness_WithPlanId_ShouldStartTrialSubscription()
    {
        var owner = TestData.NewUser(OwnerId, EnumUserRole.BusinessOwner);
        var plan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 5);

        var subscriptions = new FakeRepository<BusinessSubscription>();
        var plans = new FakeRepository<SubscriptionPlan>(new[] { plan });
        var employees = new FakeRepository<Employee>();

        var handler = new CreateBusinessCommandHandler(
            new FakeRepository<Business>(),
            new FakeRepository<User>(new[] { owner }),
            new FakeRepository<BusinessCategory>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            plans,
            subscriptions,
            NewPricing(new FakeRepository<SubscriptionPlanPrice>(), subscriptions, plans, employees),
            new StubDateTimeService(Now));

        var result = await handler.Handle(new CreateBusinessCommand
        {
            Name = "Yeni İşletme",
            BusinessType = EnumBusinessType.Barber,
            Address = new Address(3, 35, "Test Sokak", "03000"),
            PhoneNumber = new PhoneNumber("+905550000077"),
            Email = new Email("yeni@test.com"),
            OwnerId = OwnerId,
            PlanId = plan.Id
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var subscription = Assert.Single(subscriptions.Items);
        Assert.Equal(plan.Id, subscription.PlanId);
        Assert.Equal(EnumSubscriptionStatus.Trial, subscription.Status);
        Assert.Equal(Now.AddDays(SubscriptionPricingService.FallbackTrialDays), subscription.TrialEndsAt);
        Assert.True(subscription.IsActiveAt(Now));
    }

    // ===== Paket geçişleri =====

    [Fact]
    public async Task ChangePlan_ToUpperPlan_ShouldChargeAndActivateImmediately()
    {
        var business = NewBusiness();
        var currentPlan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 2);
        var targetPlan = new SubscriptionPlan("Kurumsal", 200m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 10);

        var current = NewActiveSubscription(
            currentPlan.Id, EnumBillingPeriod.Monthly, Now.AddDays(-10), Now.AddDays(20));

        var subscriptions = new FakeRepository<BusinessSubscription>(new[] { current });
        var plans = new FakeRepository<SubscriptionPlan>(new[] { currentPlan, targetPlan });
        var employees = new FakeRepository<Employee>(new[] { TestData.NewEmployee(BusinessId) });
        var payments = new FakeRepository<SubscriptionPayment>();

        var prices = new FakeRepository<SubscriptionPlanPrice>(new[]
        {
            new SubscriptionPlanPrice(targetPlan.Id, EnumBillingPeriod.Monthly, 200m, 20m, Now.AddDays(-1))
        });

        var provider = new FakePaymentProvider();

        var handler = new ChangeSubscriptionPlanCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            plans,
            subscriptions,
            payments,
            employees,
            NewPricing(prices, subscriptions, plans, employees),
            provider,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            new FakeUnitOfWork(),
            new StubDateTimeService(Now));

        var result = await handler.Handle(new ChangeSubscriptionPlanCommand
        {
            BusinessId = BusinessId,
            PlanId = targetPlan.Id,
            BillingPeriod = EnumBillingPeriod.Monthly
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var value = result.Value!;
        Assert.Equal("Upgrade", value.ChangeType);
        Assert.False(value.IsScheduled);
        Assert.Equal(240m, value.ChargeAmount);
        Assert.Single(provider.Charges);
        Assert.Equal(240m, provider.Charges[0].Amount);

        var newSubscription = subscriptions.Items.Single(s => s.PlanId == targetPlan.Id);
        Assert.Equal(EnumSubscriptionStatus.Active, newSubscription.Status);
        Assert.True(newSubscription.IsActiveAt(Now));
        Assert.Equal(EnumSubscriptionStatus.Cancelled, current.Status);
        Assert.False(current.IsActiveAt(Now));

        var payment = Assert.Single(payments.Items);
        Assert.Equal(EnumSubscriptionPaymentStatus.Paid, payment.Status);
    }

    [Fact]
    public async Task ChangePlan_ToLowerMonthlyPlan_ShouldBeScheduledAtPeriodEnd()
    {
        var business = NewBusiness();
        var currentPlan = new SubscriptionPlan("Kurumsal", 500m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 5);
        var targetPlan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 2);

        var current = NewActiveSubscription(
            currentPlan.Id, EnumBillingPeriod.Monthly, Now.AddDays(-10), Now.AddDays(20));

        var subscriptions = new FakeRepository<BusinessSubscription>(new[] { current });
        var plans = new FakeRepository<SubscriptionPlan>(new[] { currentPlan, targetPlan });
        var employees = new FakeRepository<Employee>(new[] { TestData.NewEmployee(BusinessId) });
        var payments = new FakeRepository<SubscriptionPayment>();

        var prices = new FakeRepository<SubscriptionPlanPrice>(new[]
        {
            new SubscriptionPlanPrice(targetPlan.Id, EnumBillingPeriod.Monthly, 100m, 20m, Now.AddDays(-1))
        });

        var provider = new FakePaymentProvider();

        var handler = new ChangeSubscriptionPlanCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            plans,
            subscriptions,
            payments,
            employees,
            NewPricing(prices, subscriptions, plans, employees),
            provider,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            new FakeUnitOfWork(),
            new StubDateTimeService(Now));

        var result = await handler.Handle(new ChangeSubscriptionPlanCommand
        {
            BusinessId = BusinessId,
            PlanId = targetPlan.Id,
            BillingPeriod = EnumBillingPeriod.Monthly
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var value = result.Value!;
        Assert.Equal("Downgrade", value.ChangeType);
        Assert.True(value.IsScheduled);
        Assert.Equal(Now.AddDays(20), value.EffectiveAt);
        Assert.Equal(0m, value.ChargeAmount);
        Assert.Empty(provider.Charges);
        Assert.Empty(payments.Items);

        Assert.Equal(Now.AddDays(20), current.CancelEffectiveAt);
        Assert.Equal(EnumSubscriptionStatus.Cancelled, current.Status);

        var scheduled = subscriptions.Items.Single(s => s.PlanId == targetPlan.Id);
        Assert.Equal(Now.AddDays(20), scheduled.StartAt);
        Assert.False(scheduled.IsActiveAt(Now));
    }

    [Fact]
    public async Task ChangePlan_ToLowerYearlyPlan_ShouldApplyUnusedTimeCredit()
    {
        var business = NewBusiness();
        var currentPlan = new SubscriptionPlan("Kurumsal", 1200m, "TRY", EnumBillingPeriod.Yearly, maxEmployeeCount: 5);
        var targetPlan = new SubscriptionPlan("Başlangıç", 600m, "TRY", EnumBillingPeriod.Yearly, maxEmployeeCount: 2);

        var periodStart = new DateTime(2025, 9, 10, 9, 0, 0, DateTimeKind.Utc);
        var periodEnd = periodStart.AddYears(1);

        var current = NewActiveSubscription(currentPlan.Id, EnumBillingPeriod.Yearly, periodStart, periodEnd);

        var originalPayment = new SubscriptionPayment(
            BusinessId,
            current.Id,
            planPriceId: null,
            netAmount: 1200m,
            vatRate: 20m,
            grossAmount: 1440m,
            currency: "TRY",
            billingPeriod: EnumBillingPeriod.Yearly,
            periodStart,
            periodEnd,
            provider: "Masterpass");
        originalPayment.MarkPaid("tx-old", periodStart);

        var subscriptions = new FakeRepository<BusinessSubscription>(new[] { current });
        var plans = new FakeRepository<SubscriptionPlan>(new[] { currentPlan, targetPlan });
        var employees = new FakeRepository<Employee>(new[] { TestData.NewEmployee(BusinessId) });
        var payments = new FakeRepository<SubscriptionPayment>(new[] { originalPayment });

        var prices = new FakeRepository<SubscriptionPlanPrice>(new[]
        {
            new SubscriptionPlanPrice(targetPlan.Id, EnumBillingPeriod.Yearly, 600m, 20m, Now.AddDays(-1))
        });

        var provider = new FakePaymentProvider();

        var handler = new ChangeSubscriptionPlanCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            plans,
            subscriptions,
            payments,
            employees,
            NewPricing(prices, subscriptions, plans, employees),
            provider,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            new FakeUnitOfWork(),
            new StubDateTimeService(Now));

        var result = await handler.Handle(new ChangeSubscriptionPlanCommand
        {
            BusinessId = BusinessId,
            PlanId = targetPlan.Id,
            BillingPeriod = EnumBillingPeriod.Yearly
        }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);

        var value = result.Value!;
        Assert.Equal("Downgrade", value.ChangeType);
        Assert.False(value.IsScheduled);
        Assert.Equal(600m, value.CreditApplied);
        Assert.Equal(120m, value.ChargeAmount);

        var charge = Assert.Single(provider.Charges);
        Assert.Equal(120m, charge.Amount);

        Assert.Equal(EnumSubscriptionStatus.Cancelled, current.Status);
        Assert.False(current.IsActiveAt(Now));

        var newSubscription = subscriptions.Items.Single(s => s.PlanId == targetPlan.Id);
        Assert.Equal(EnumSubscriptionStatus.Active, newSubscription.Status);
        Assert.True(newSubscription.IsActiveAt(Now));
    }

    [Fact]
    public async Task ChangePlan_ToLowerPlanBelowActiveEmployees_ShouldBeRejected()
    {
        var business = NewBusiness();
        var currentPlan = new SubscriptionPlan("Kurumsal", 500m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 5);
        var targetPlan = new SubscriptionPlan("Başlangıç", 100m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 2);

        var current = NewActiveSubscription(
            currentPlan.Id, EnumBillingPeriod.Monthly, Now.AddDays(-10), Now.AddDays(20));

        var subscriptions = new FakeRepository<BusinessSubscription>(new[] { current });
        var plans = new FakeRepository<SubscriptionPlan>(new[] { currentPlan, targetPlan });
        var employees = new FakeRepository<Employee>(new[]
        {
            TestData.NewEmployee(BusinessId),
            TestData.NewEmployee(BusinessId),
            TestData.NewEmployee(BusinessId)
        });
        var payments = new FakeRepository<SubscriptionPayment>();

        var prices = new FakeRepository<SubscriptionPlanPrice>(new[]
        {
            new SubscriptionPlanPrice(targetPlan.Id, EnumBillingPeriod.Monthly, 100m, 20m, Now.AddDays(-1))
        });

        var handler = new ChangeSubscriptionPlanCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            plans,
            subscriptions,
            payments,
            employees,
            NewPricing(prices, subscriptions, plans, employees),
            new FakePaymentProvider(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            new FakeUnitOfWork(),
            new StubDateTimeService(Now));

        var result = await handler.Handle(new ChangeSubscriptionPlanCommand
        {
            BusinessId = BusinessId,
            PlanId = targetPlan.Id,
            BillingPeriod = EnumBillingPeriod.Monthly
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("PLAN_EMPLOYEE_LIMIT_EXCEEDED", result.Error!.Code);
    }
}
