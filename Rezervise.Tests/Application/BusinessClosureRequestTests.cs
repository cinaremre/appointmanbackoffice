using Rezervise.Application.Features.Admin.Businesses.Commands.ApproveBusinessClosureByAdmin;
using Rezervise.Application.Features.Admin.Businesses.Queries.GetBusinesses;
using Rezervise.Application.Features.Businesses.Commands.CancelClosureRequest;
using Rezervise.Application.Features.Businesses.Commands.DeactivateBusiness;
using Rezervise.Domain.Entities;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// İşletme kapatma akışı: kapatma talebi oluşturma, vazgeçme ve backoffice
/// onayıyla kapatma kuralları.
/// </summary>
public class BusinessClosureRequestTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid AdminId = Guid.NewGuid();

    private static DeactivateBusinessCommandHandler CreateDeactivateHandler(
        Business business,
        Guid callerId)
        => new(
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(callerId, "BusinessOwner"));

    private static CancelClosureRequestCommandHandler CreateCancelHandler(
        Business business,
        Guid callerId)
        => new(
            new FakeRepository<Business>(new[] { business }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(callerId, "BusinessOwner"));

    private static ApproveBusinessClosureByAdminCommandHandler CreateApproveClosureHandler(
        Business business,
        FakeRepository<Notification> notifications,
        TestAdminAuditSink auditSink)
        => new(
            new FakeRepository<Business>(new[] { business }),
            notifications,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(AdminId, "PlatformAdmin"),
            auditSink,
            new TestAdminAuditContext());

    [Fact]
    public async Task Deactivate_ShouldCreateClosureRequest_AndKeepBusinessActive()
    {
        var business = TestData.NewBusiness(OwnerId);
        var handler = CreateDeactivateHandler(business, OwnerId);

        var result = await handler.Handle(
            new DeactivateBusinessCommand { BusinessId = business.Id, OwnerId = OwnerId, Reason = "Taşınma" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(business.IsActive);
        Assert.True(business.IsClosureRequested);
        Assert.NotNull(business.ClosureRequestedAt);
        Assert.Equal("Taşınma", business.ClosureRequestReason);
        Assert.Null(business.ClosedAt);
    }

    [Fact]
    public async Task Deactivate_ShouldFail_WhenBusinessIsNotApproved()
    {
        var business = TestData.NewBusiness(OwnerId, approved: false);
        var handler = CreateDeactivateHandler(business, OwnerId);

        var result = await handler.Handle(
            new DeactivateBusinessCommand { BusinessId = business.Id, OwnerId = OwnerId, Reason = "Taşınma" },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BUSINESS_RULE_VIOLATION", result.Error!.Code);
        Assert.False(business.IsClosureRequested);
        Assert.True(business.IsActive);
    }

    [Fact]
    public async Task Deactivate_ShouldBeIdempotent_WhenRequestAlreadyExists()
    {
        var business = TestData.NewBusiness(OwnerId);
        business.RequestClosure(OwnerId.ToString(), "İlk talep");

        var handler = CreateDeactivateHandler(business, OwnerId);

        var result = await handler.Handle(
            new DeactivateBusinessCommand { BusinessId = business.Id, OwnerId = OwnerId, Reason = "İkinci talep" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(business.IsActive);
        Assert.True(business.IsClosureRequested);
        // İlk talep korunur; ikinci gönderim talebi değiştirmez.
        Assert.Equal("İlk talep", business.ClosureRequestReason);
    }

    [Fact]
    public async Task CancelClosure_ShouldClearPendingRequest_AndKeepBusinessActive()
    {
        var business = TestData.NewBusiness(OwnerId);
        business.RequestClosure(OwnerId.ToString(), "Taşınma");

        var handler = CreateCancelHandler(business, OwnerId);

        var result = await handler.Handle(
            new CancelClosureRequestCommand { BusinessId = business.Id, OwnerId = OwnerId },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(business.IsActive);
        Assert.False(business.IsClosureRequested);
        Assert.Null(business.ClosureRequestedAt);
        Assert.Null(business.ClosureRequestReason);
        Assert.Null(business.ClosedAt);
    }

    [Fact]
    public async Task CancelClosure_ShouldBeIdempotent_WhenNoRequestExists()
    {
        var business = TestData.NewBusiness(OwnerId);
        var handler = CreateCancelHandler(business, OwnerId);

        var result = await handler.Handle(
            new CancelClosureRequestCommand { BusinessId = business.Id, OwnerId = OwnerId },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(business.IsActive);
        Assert.False(business.IsClosureRequested);
    }

    [Fact]
    public async Task CancelClosure_ShouldFail_WhenCallerIsNotOwner()
    {
        var business = TestData.NewBusiness(OwnerId);
        business.RequestClosure(OwnerId.ToString(), "Taşınma");

        var handler = CreateCancelHandler(business, Guid.NewGuid());

        var result = await handler.Handle(
            new CancelClosureRequestCommand { BusinessId = business.Id, OwnerId = OwnerId },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UNAUTHORIZED", result.Error!.Code);
        Assert.True(business.IsClosureRequested);
    }

    [Fact]
    public async Task ApproveClosure_ShouldCloseBusiness_NotifyOwnerAndWriteAudit()
    {
        var business = TestData.NewBusiness(OwnerId);
        business.RequestClosure(OwnerId.ToString(), "Taşınma");
        var notifications = new FakeRepository<Notification>();
        var auditSink = new TestAdminAuditSink();

        var handler = CreateApproveClosureHandler(business, notifications, auditSink);

        var result = await handler.Handle(
            new ApproveBusinessClosureByAdminCommand { BusinessId = business.Id, Reason = "Talep uygun" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(business.IsActive);
        Assert.False(business.IsClosureRequested);
        Assert.NotNull(business.ClosedAt);

        var notification = Assert.Single(notifications.Items);
        Assert.Equal(business.OwnerId, notification.UserId);

        var audit = Assert.Single(auditSink.Entries);
        Assert.Equal("ApproveClosure", audit.Action);
    }

    [Fact]
    public async Task ApproveClosure_ShouldFail_WhenNoRequestExists()
    {
        var business = TestData.NewBusiness(OwnerId);
        var notifications = new FakeRepository<Notification>();
        var auditSink = new TestAdminAuditSink();

        var handler = CreateApproveClosureHandler(business, notifications, auditSink);

        var result = await handler.Handle(
            new ApproveBusinessClosureByAdminCommand { BusinessId = business.Id, Reason = "Talep uygun" },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CONFLICT", result.Error!.Code);
        Assert.True(business.IsActive);
        Assert.Empty(notifications.Items);
        Assert.Empty(auditSink.Entries);
    }

    [Fact]
    public async Task GetBusinesses_ShouldReportClosureRequestedStatus()
    {
        var business = TestData.NewBusiness(OwnerId);
        business.RequestClosure(OwnerId.ToString(), "Taşınma");

        var handler = new GetBusinessesQueryHandler(new FakeRepository<Business>(new[] { business }), new FakeRepository<City>());

        var result = await handler.Handle(new GetBusinessesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("ClosureRequested", Assert.Single(result.Value!.Items).Status);
    }

    [Fact]
    public async Task GetBusinesses_ShouldReportClosedStatus_AfterApprovedClosure()
    {
        var business = TestData.NewBusiness(OwnerId);
        business.RequestClosure(OwnerId.ToString(), "Taşınma");
        business.ApproveClosure(AdminId.ToString(), "Talep uygun");

        var handler = new GetBusinessesQueryHandler(new FakeRepository<Business>(new[] { business }), new FakeRepository<City>());

        var result = await handler.Handle(new GetBusinessesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Closed", Assert.Single(result.Value!.Items).Status);
    }
}
