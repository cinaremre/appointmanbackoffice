using Microsoft.Extensions.Configuration;
using Rezervise.Application.Common.Behaviors;
using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Capacity;
using Rezervise.Application.Features.Cash.Commands.OpenCashSession;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Tests.Fakes;
using static Rezervise.Tests.Application.FeatureGateAndApiTests;

namespace Rezervise.Tests.Application;

public sealed class CapacityHandlerTests
{
    private readonly Guid owner = Guid.NewGuid(), business = Guid.NewGuid(), staff = Guid.NewGuid(), service = Guid.NewGuid();
    private readonly StubDateTimeService clock = new(new DateTime(2027, 1, 1, 8, 0, 0, DateTimeKind.Utc));

    [Theory]
    [InlineData(false, false, "FEATURE_NOT_ENABLED")]
    [InlineData(true, true, "FORBIDDEN")]
    [InlineData(true, false, null)]
    public async Task Queue_RejectsDisabledAndOtherBusinessesBeforeWriting(bool enabled, bool other, string? error)
    {
        using var db = new FakeUnitOfWork();
        await db.Repository<Business>().AddAsync(TestData.NewBusiness(owner, business));
        var scope = new CapacityScope(db, TestCurrentUserService.For(other ? Guid.NewGuid() : owner, "BusinessOwner"), new StubFeatureAccess { Enabled = enabled });
        var handler = new OperationsHandler(scope, db, clock);
        var result = await handler.Handle(new QueueRequest(business, Input: new WalkInInput("Ayşe", null, null, null)), default);
        Assert.Equal(error, result.Error?.Code);
        Assert.Equal(error == null ? 1 : 0, db.RepositoryFor<WalkInEntry>().Items.Count);
    }

    [Fact]
    public async Task RegisterOnlyCommand_UsesPersistedTenantForFeatureCheck()
    {
        using var db = new FakeUnitOfWork();
        var register = new CashRegister("Kasa", business);
        await db.Repository<CashRegister>().AddAsync(register);
        var access = new StubFeatureAccess();
        var gate = new FeatureGateBehavior<OpenCashSessionCommand, Result<Guid>>(access, TestCurrentUserService.For(owner, "BusinessOwner"), db);
        var result = await gate.Handle(new OpenCashSessionCommand { CashRegisterId = register.Id }, _ => throw new InvalidOperationException(), default);
        Assert.Equal("FEATURE_NOT_ENABLED", result.Error!.Code);
        Assert.Equal(FeatureCodes.CashManagement, access.LastCode);
    }

    [Fact]
    public async Task Waitlist_PackagePriority_RespectsBusinessAndExpiry()
    {
        using var db = new FakeUnitOfWork();
        var b = TestData.NewBusiness(owner, business);
        b.AutoOffer = true;
        b.WaitlistPriority = "Package";
        await db.Repository<Business>().AddAsync(b);
        await db.Repository<ReleasedSlot>().AddAsync(new ReleasedSlot
            { BusinessId = business, ServiceId = service, EmployeeId = staff, SlotStart = clock.UtcNow.AddHours(2) });
        var candidates = Enumerable.Range(0, 3).Select(_ => new WaitlistEntry(business, Guid.NewGuid(), service, clock.UtcNow)).ToList();
        foreach (var entry in candidates) await db.Repository<WaitlistEntry>().AddAsync(entry);
        var packages = db.Repository<CustomerPackage>();
        await packages.AddAsync(new CustomerPackage(Guid.NewGuid(), candidates[0].CustomerId, Guid.NewGuid(), 5, clock.UtcNow));
        await packages.AddAsync(new CustomerPackage(business, candidates[1].CustomerId, Guid.NewGuid(), 1, clock.UtcNow.AddDays(-2)));
        await packages.AddAsync(new CustomerPackage(business, candidates[2].CustomerId, Guid.NewGuid(), 5, clock.UtcNow));
        await new WaitlistSweep(db, new StubFeatureAccess { Enabled = true }, clock, new FakeEmailQueue()).Run(default);
        Assert.Equal(candidates[2].Id, Assert.Single(db.RepositoryFor<WaitlistOffer>().Items).WaitlistEntryId);
    }

    [Fact]
    public async Task Waitlist_NoDuplicateOffers_ExpiresAndCascades()
    {
        using var db = new FakeUnitOfWork();
        var b = TestData.NewBusiness(owner, business);
        b.AutoOffer = true;
        await db.Repository<Business>().AddAsync(b);
        var slot = new ReleasedSlot { BusinessId = business, ServiceId = service, EmployeeId = staff, SlotStart = clock.UtcNow.AddHours(2) };
        await db.Repository<ReleasedSlot>().AddAsync(slot);
        for (var i = 0; i < 2; i++) await db.Repository<WaitlistEntry>().AddAsync(new WaitlistEntry(business, Guid.NewGuid(), service, clock.UtcNow));
        var access = new StubFeatureAccess();
        var worker = new WaitlistSweep(db, access, clock, new FakeEmailQueue());
        await worker.Run(default);
        Assert.Empty(db.RepositoryFor<WaitlistOffer>().Items);
        access.Enabled = true;
        await worker.Run(default);
        await worker.Run(default);
        var first = Assert.Single(db.RepositoryFor<WaitlistOffer>().Items);
        clock.UtcNow = first.ExpiresAt;
        await worker.Run(default);
        Assert.Equal(EnumWaitlistOfferStatus.Expired, first.Status);
        var next = Assert.Single(db.RepositoryFor<WaitlistOffer>().Items.Where(x => x.Status == EnumWaitlistOfferStatus.Pending));
        Assert.NotEqual(first.WaitlistEntryId, next.WaitlistEntryId);
    }

    [Fact]
    public async Task Pricing_ChoosesPriority_AndReservesOnce()
    {
        using var db = new FakeUnitOfWork();
        var access = new StubFeatureAccess { Enabled = true };
        var booking = new BookingCapacity(db, access, clock);
        var high = new PriceRule { BusinessId = business, Priority = 10, DiscountValue = 20, MaxUses = 1 };
        var low = new PriceRule { BusinessId = business, Priority = 1, DiscountValue = 10 };
        await db.Repository<PriceRule>().AddAsync(low);
        await db.Repository<PriceRule>().AddAsync(high);
        var item = TestData.NewService(business, service);
        var a = TestData.NewAppointment(Guid.NewGuid(), owner, business, service, staff, clock.UtcNow.AddHours(1));
        Assert.Null(await booking.ReserveAsync(a, item, 1, null, default));
        Assert.Equal(high.Id, a.PriceRuleId);
        Assert.Equal(1, high.Uses);
        Assert.Equal(low, await booking.RuleAsync(business, service, staff, a.AppointmentDate, default));
        access.Enabled = false;
        Assert.Null(await booking.RuleAsync(business, service, staff, a.AppointmentDate, default));
    }

    [Fact]
    public async Task DraftSale_RequiresCompletionAndPreventsDuplicates()
    {
        using var db = new FakeUnitOfWork();
        var a = TestData.NewAppointment(Guid.NewGuid(), owner, business, service, staff, clock.UtcNow.AddHours(-1), EnumAppointmentStatus.Completed);
        a.Snapshot(100m, "TRY", 2, new PriceRule { DiscountValue = 10 }, null);
        var result = await CustomerOperations.CreateDraft(db, a, clock.UtcNow, default);
        Assert.True(result.IsSuccess);
        Assert.True((await CustomerOperations.CreateDraft(db, a, clock.UtcNow, default)).IsFailure);
        var sale = Assert.Single(db.RepositoryFor<Sale>().Items);
        Assert.Equal(180m, sale.GrandTotal);
        Assert.Equal(EnumSaleStatus.Pending, sale.Status);
        Assert.Empty(db.RepositoryFor<Payment>().Items);
    }

    [Fact]
    public void SharedSeats_OnlyCountsExactSessionsAndHonoursBuffer()
    {
        var start = clock.UtcNow.AddHours(1);
        var a = TestData.NewAppointment(Guid.NewGuid(), owner, business, service, staff, start);
        var end = start.AddMinutes(30);
        a.SetEndTime(end);
        a.Snapshot(10,"TRY",2,null,null);
        Assert.Equal(1, BookingCapacity.Seats([a], service, start, end, 5, 3));
        Assert.Equal(0, BookingCapacity.Seats([a], service, start, end, 0, 2));
        Assert.Equal(0, BookingCapacity.Seats([a], Guid.NewGuid(), start, end, 0, 5));
        Assert.Equal(0, BookingCapacity.Seats([a], service, end, end.AddMinutes(30), 5, 3));
        Assert.Equal(3, BookingCapacity.Seats([a], service, end, end.AddMinutes(30), 0, 3));
    }

    [Fact]
    public async Task Completion_AccruesOnceWithoutCashAndReversesRefund()
    {
        using var db = new FakeUnitOfWork();
        var b = TestData.NewBusiness(owner,business);
        b.DraftSaleOnCompletion = false;
        await db.Repository<Business>().AddAsync(b);
        var a = TestData.NewAppointment(Guid.NewGuid(), owner, business, service, staff, clock.UtcNow.AddHours(-1), EnumAppointmentStatus.Completed);
        a.Snapshot(100,"TRY",1,null,null);
        await db.Repository<Appointment>().AddAsync(a);
        await db.Repository<CommissionRule>().AddAsync(new CommissionRule(business,EnumCommissionCalculationType.ServicePercent,
            .2m,0,clock.UtcNow.AddDays(-1),null,staff,service,null));
        var handler = new AppointmentAutomation(db,new StubFeatureAccess { Enabled=true },clock);
        var evt = new Rezervise.Application.Common.Services.DomainEventNotification(
            new Rezervise.Domain.Events.Appointment.AppointmentCompletedEvent(a.Id,owner,business,service,staff,a.AppointmentDate));
        await handler.Handle(evt,default);
        await handler.Handle(evt,default);
        Assert.Empty(db.RepositoryFor<Sale>().Items);
        var entry = Assert.Single(db.RepositoryFor<CommissionAccrual>().Items);
        Assert.Equal(20,entry.CommissionAmount);
        var remaining = entry.ApplyRefund(25,clock.UtcNow);
        Assert.Equal(EnumCommissionAccrualStatus.Reversed,entry.Status);
        Assert.Equal(15,remaining!.CommissionAmount);
        Assert.Null(remaining.ApplyRefund(75,clock.UtcNow));
    }

    [Fact]
    public async Task OwnerReview_IsScopedAndRequiresReason()
    {
        using var db = new FakeUnitOfWork();
        var features = new StubFeatureAccess();
        await db.Repository<Business>().AddAsync(TestData.NewBusiness(owner,business));
        var entry = new BlacklistEntry(Guid.NewGuid(),business,3);
        await db.Repository<BlacklistEntry>().AddAsync(entry);
        var handler = new CustomerOperations(new CapacityScope(db,TestCurrentUserService.For(owner,"BusinessOwner"),features),db,clock,features);
        Assert.True((await handler.Handle(new ReviewBlacklist(Guid.NewGuid(),entry.Id,"İncelendi"),default)).IsFailure);
        Assert.True((await handler.Handle(new ReviewBlacklist(business,entry.Id,""),default)).IsFailure);
        Assert.Null(entry.RemovedAt);
        Assert.True((await handler.Handle(new ReviewBlacklist(business,entry.Id,"İncelendi"),default)).IsSuccess);
        Assert.NotNull(entry.RemovedAt);
    }

    private sealed class Transport : IMessageSender, IPushQueue
    {
        public int Count;
        public string Seal(string message) => message;
        public string Open(string message) => message;
        public Delivery Response = new(true);
        public bool Enabled(string channel) => true;
        public Task<bool> EnqueueAsync(PushMessage message, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<Delivery> Send(string channel, string phone, string template, string text, CancellationToken ct)
        {
            Count++;
            return Task.FromResult(Response);
        }
    }

    [Fact]
    public async Task Receipt_ReleasesQuotaOnceAndHonoursPhoneStop()
    {
        using var db = new FakeUnitOfWork();
        using var metrics = new RezerviseMetrics();
        var features = new StubFeatureAccess { Enabled = true };
        var transport = new Transport();
        var handler = new Messaging(db, features, clock, transport,
            new CapacityScope(db, TestCurrentUserService.For(owner, "BusinessOwner"), features),
            new FakeEmailQueue(), transport, new ConfigurationBuilder().Build(), metrics);
        var feature = new FeatureDefinition(Rezervise.Domain.Common.FeatureCodes.SmsReminder, "SMS");
        await db.Repository<FeatureDefinition>().AddAsync(feature);
        var usage = new FeatureUsage(business, feature.Id, "2026-01", 4);
        await db.Repository<FeatureUsage>().AddAsync(usage);
        await db.Repository<MessageLog>().AddAsync(new MessageLog { BusinessId=business, To="+905551111111",
            Channel="Sms", Status="Accepted", UsagePeriod="2026-01", ProviderId="test-1" });
        Assert.False(await handler.Receipt("WhatsApp","test-1","Failed",default));
        for (int i = 0; i < 2; i++)
        {
            Assert.True(await handler.Receipt("Sms","test-1","Failed",default));
            Assert.True(await handler.Receipt("Sms","test-1","STOP",default));
        }
        Assert.Equal(3, usage.UsedQuantity);
        Assert.Equal(Messaging.PhoneKey("05551111111"), Assert.Single(db.RepositoryFor<PhoneOptOut>().Items).PhoneHash);
    }

    [Fact]
    public async Task Messaging_RequiresConsentAndRespectsStop()
    {
        using var db = new FakeUnitOfWork();
        using var metrics = new RezerviseMetrics();
        await db.Repository<Business>().AddAsync(TestData.NewBusiness(owner, business));
        await db.Repository<User>().AddAsync(TestData.NewUser(owner));
        var features = new StubFeatureAccess { Enabled = true };
        var scope = new CapacityScope(db, TestCurrentUserService.For(owner, "BusinessOwner"), features);
        var transport = new Transport();
        var handler = new Messaging(db, features, clock, transport, scope, new FakeEmailQueue(), transport, new ConfigurationBuilder().Build(), metrics);
        var test = new MessagingRequest(business, "test-send", Channel: "Sms");
        Assert.True((await handler.Handle(test, default)).IsFailure);
        Assert.Empty(db.RepositoryFor<MessageLog>().Items);
        await db.Repository<CustomerCommunicationPreference>().AddAsync(new CustomerCommunicationPreference(business, owner,
            EnumConsentChannel.Sms, EnumConsentPurpose.Transactional, true));
        var tenant = await db.Repository<Business>().GetByIdAsync(business);
        tenant!.SmsSpendLimit = 0;
        Assert.True((await handler.Handle(test, default)).IsFailure);
        Assert.Empty(db.RepositoryFor<MessageLog>().Items);
        tenant.SmsSpendLimit = null;
        Assert.True((await handler.Handle(test, default)).IsSuccess);
        Assert.True((await handler.Handle(test with { Section = "stop" }, default)).IsSuccess);
        Assert.True((await handler.Handle(test, default)).IsFailure);
        Assert.Equal(1, transport.Count);
        Assert.Single(db.RepositoryFor<MessageLog>().Items);
    }
}
