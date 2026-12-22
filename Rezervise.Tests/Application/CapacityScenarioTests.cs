using Microsoft.Extensions.Configuration;
using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Features.Capacity;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests.Fakes;
using static Rezervise.Tests.Application.FeatureGateAndApiTests;
using System.Diagnostics;

namespace Rezervise.Tests.Application;

public sealed class CapacityScenarioTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private readonly Guid owner = Guid.NewGuid(), business = Guid.NewGuid(), service = Guid.NewGuid(), staff = Guid.NewGuid();
    private readonly StubDateTimeService clock = new(new DateTime(2027, 1, 4, 6, 0, 0, DateTimeKind.Utc));
    private readonly StubFeatureAccess features = new() { Enabled = true };

    [Fact]
    public async Task PublicSchedule_SharesOnlyMatchingSessionAndChecksOtherEmployeesRoomUsage()
    {
        using var db = new FakeUnitOfWork();
        var b = TestData.NewBusiness(owner, business);
        var employee = TestData.NewEmployee(business, staff);
        TestData.AddEmployeeService(employee, service);
        TestData.AddBusinessWorkingHour(b, DayOfWeek.Monday, TimeSpan.FromHours(10), TimeSpan.FromHours(17));
        TestData.AddEmployeeWorkingHour(employee, DayOfWeek.Monday, TimeSpan.FromHours(10), TimeSpan.FromHours(17));
        await db.Repository<Business>().AddAsync(b);
        await db.Repository<Employee>().AddAsync(employee);
        var selected = TestData.NewService(business, service);
        selected.GroupCapacity = 3;
        var room = new Resource { BusinessId = business, Name = "Oda", Capacity = 3 };
        await db.Repository<Resource>().AddAsync(room);
        await db.Repository<ServiceResource>().AddAsync(new ServiceResource { ResourceId = room.Id, ServiceId = service, Quantity = 1 });
        var start = clock.UtcNow.AddHours(1);
        var end = start.AddMinutes(30);
        var booked = TestData.NewAppointment(Guid.NewGuid(), owner, business, service, staff, start, endTime: end);
        var booking = new BookingCapacity(db, features, clock);
        Assert.Null(await booking.ReserveAsync(booked, selected, 2, null, default));
        await db.Repository<Appointment>().AddAsync(booked);
        var preview = new PublicAvailability(db, booking, clock);
        Assert.Equal(start, await preview.First(business, [selected], 1, default));
        var other = TestData.NewAppointment(Guid.NewGuid(), Guid.NewGuid(), business, service, Guid.NewGuid(), start, endTime: end);
        Assert.Null(await booking.ReserveAsync(other, selected, 1, null, default));
        await db.Repository<Appointment>().AddAsync(other);
        Assert.Equal(end, await preview.First(business, [selected], 1, default));
        var rejected = TestData.NewAppointment(Guid.NewGuid(), Guid.NewGuid(), business, service, staff, start, endTime: end);
        Assert.NotNull(await booking.ReserveAsync(rejected, selected, 1, null, default));
    }

    [Fact]
    public async Task ThirtyDays_TenThousandAppointments_GroupedInBusinessTime()
    {
        using var db = new FakeUnitOfWork();
        var b = TestData.NewBusiness(owner, business);
        await db.Repository<Business>().AddAsync(b);
        var first = clock.ToUtc(clock.ToBusinessLocalTime(clock.UtcNow).Date.AddDays(-29));
        foreach (var day in Enum.GetValues<DayOfWeek>()) TestData.AddBusinessWorkingHour(b, day, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
        for (int i = 0; i < 20; i++)
        {
            var employee = TestData.NewEmployee(business, Guid.NewGuid());
            foreach (var day in Enum.GetValues<DayOfWeek>()) TestData.AddEmployeeWorkingHour(employee, day, TimeSpan.FromHours(9), TimeSpan.FromHours(18));
            await db.Repository<Employee>().AddAsync(employee);
            for (int slot = 0; slot < 500; slot++)
            {
                var start = first.AddDays(slot / 17).AddHours(9).AddMinutes(30 * (slot % 17));
                var appointment = TestData.NewAppointment(Guid.NewGuid(), owner, business, service, employee.Id, start,
                    EnumAppointmentStatus.Completed, start.AddMinutes(30));
                appointment.Snapshot(100, "TRY", 1, null, null);
                await db.Repository<Appointment>().AddAsync(appointment);
            }
        }
        var scope = new CapacityScope(db, TestCurrentUserService.For(owner, "BusinessOwner"), features);
        var handler = new ReportHandler(scope, db, clock, features);
        var query = new CapacityReport(business, "occupancy", null, null, "day", 14);
        var timer = Stopwatch.StartNew();
        var result = await handler.Handle(query, default);
        timer.Stop();
        output.WriteLine($"30 days, 10000 appointments, in-memory report: {timer.ElapsedMilliseconds} ms");
        Assert.True(result.IsSuccess, result.Error?.Message);
        var data = System.Text.Json.JsonSerializer.SerializeToElement(result.Value);
        Assert.Equal(10000, data.GetProperty("Total").GetInt32());
        Assert.Equal(30, data.GetProperty("Items").GetArrayLength());
        Assert.Equal(1000000m, data.GetProperty("Items").EnumerateArray().Sum(x => x.GetProperty("Revenue").GetDecimal()));
    }

    private sealed class RetryTransport : IMessageSender, IPushQueue
    {
        public int Attempts;
        public string Seal(string message) => message;
        public string Open(string message) => message;
        public bool Enabled(string channel) => true;
        public Task<bool> EnqueueAsync(PushMessage message, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<Delivery> Send(string channel, string phone, string template, string text, CancellationToken ct)
            => Task.FromResult(++Attempts == 1 ? new Delivery(false, Retry: true) : new Delivery(true, "confirmed"));
    }

    [Fact]
    public async Task Retry_UsesSameReservationAndRequiresReceiptBeforeDelivery()
    {
        using var db = new FakeUnitOfWork();
        using var metrics = new RezerviseMetrics();
        var b = TestData.NewBusiness(owner, business);
        b.SmsEnabled = true;
        await db.Repository<Business>().AddAsync(b);
        var customer = TestData.NewUser(owner);
        await db.Repository<User>().AddAsync(customer);
        await db.Repository<CustomerCommunicationPreference>().AddAsync(new CustomerCommunicationPreference(business, owner,
            EnumConsentChannel.Sms, EnumConsentPurpose.Transactional, true));
        var scope = new CapacityScope(db, TestCurrentUserService.For(owner, "BusinessOwner"), features);
        var transport = new RetryTransport();
        var messaging = new Messaging(db, features, clock, transport, scope, new FakeEmailQueue(), transport, new ConfigurationBuilder().Build(), metrics);
        var row = new MessageLog
        {
            BusinessId = business,
            Channel = "Sms",
            To = "+905551111111",
            Template = "Waitlist",
            Status = "Queued",
            RecipientId = owner,
            Payload = "test",
            DueAt = clock.UtcNow,
            ValidUntil = clock.UtcNow.AddMinutes(20)
        };
        await db.Repository<MessageLog>().AddAsync(row);
        await messaging.Sweep(default);
        Assert.Equal("Retry", row.Status);
        await messaging.Sweep(default);
        Assert.Equal(1, transport.Attempts);
        clock.UtcNow = clock.UtcNow.AddMinutes(5);
        await messaging.Sweep(default);
        Assert.Equal("Accepted", row.Status);
        Assert.Null(row.DeliveredAt);
        Assert.True(await messaging.Receipt("Sms", "confirmed", "Delivered", default));
        Assert.Equal(clock.UtcNow, row.DeliveredAt);
        Assert.Null(row.Payload);
        Assert.Single(db.RepositoryFor<MessageLog>().Items);
    }
}
