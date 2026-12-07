using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Tests.Application;

/// <summary>
/// İzin onay akışı: talep oluşturma, onaylama, reddetme, iptal ve
/// düzenleme sonrası durum geçişleri. En kritik kural: onaylı izni
/// çalışan düzenlerse tekrar onaya düşer, işletme sahibi düzenlerse
/// onaylı kalır.
/// </summary>
public class TimeOffApprovalFlowTests
{
    private static readonly Guid EmployeeId = Guid.NewGuid();
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid RequesterId = Guid.NewGuid();
    private static readonly Guid ReviewerId = Guid.NewGuid();

    [Fact]
    public void Submit_WithApprovalRequired_StartsPending()
    {
        var timeOff = NewTimeOff();

        timeOff.Submit(requiresApproval: true, requestedByUserId: RequesterId);

        Assert.Equal(EnumTimeOffStatus.Pending, timeOff.Status);
        Assert.True(timeOff.IsPending);
        Assert.False(timeOff.IsApproved);
        Assert.True(timeOff.RequiresApproval);
        Assert.Equal(RequesterId, timeOff.RequestedByUserId);
    }

    [Fact]
    public void Submit_WithoutApprovalRequired_StartsApproved()
    {
        var timeOff = NewTimeOff();

        timeOff.Submit(requiresApproval: false, requestedByUserId: ReviewerId);

        Assert.Equal(EnumTimeOffStatus.Approved, timeOff.Status);
        Assert.True(timeOff.IsApproved);
    }

    [Fact]
    public void Approve_PendingBecomesApproved_AndRecordsReviewer()
    {
        var timeOff = NewTimeOff();
        timeOff.Submit(requiresApproval: true, requestedByUserId: RequesterId);

        timeOff.Approve(ReviewerId);

        Assert.Equal(EnumTimeOffStatus.Approved, timeOff.Status);
        Assert.Equal(ReviewerId, timeOff.ReviewedByUserId);
        Assert.NotNull(timeOff.ReviewedAt);
    }

    [Fact]
    public void Reject_PendingBecomesRejected_WithReason()
    {
        var timeOff = NewTimeOff();
        timeOff.Submit(requiresApproval: true, requestedByUserId: RequesterId);

        timeOff.Reject(ReviewerId, "Vardiya çakışması");

        Assert.Equal(EnumTimeOffStatus.Rejected, timeOff.Status);
        Assert.Equal("Vardiya çakışması", timeOff.RejectionReason);
        Assert.Equal(ReviewerId, timeOff.ReviewedByUserId);
    }

    [Fact]
    public void Reject_WithEmptyReason_Throws()
    {
        var timeOff = NewTimeOff();
        timeOff.Submit(requiresApproval: true, requestedByUserId: RequesterId);

        Assert.Throws<DomainException>(() => timeOff.Reject(ReviewerId, "   "));
    }

    [Fact]
    public void Approve_WhenNotPending_Throws()
    {
        var timeOff = NewTimeOff();
        timeOff.Submit(requiresApproval: false, requestedByUserId: ReviewerId);

        Assert.Throws<DomainException>(() => timeOff.Approve(ReviewerId));
    }

    [Fact]
    public void Submit_OnCancelled_Throws()
    {
        var timeOff = NewTimeOff();
        timeOff.Submit(requiresApproval: false, requestedByUserId: ReviewerId);
        timeOff.Cancel(RequesterId);

        Assert.Equal(EnumTimeOffStatus.Cancelled, timeOff.Status);
        Assert.Throws<DomainException>(() => timeOff.Submit(requiresApproval: true, requestedByUserId: RequesterId));
    }

    [Fact]
    public void Update_ByEmployee_OnApproved_ReturnsToPending()
    {
        var timeOff = NewTimeOff();
        timeOff.Submit(requiresApproval: true, requestedByUserId: RequesterId);
        timeOff.Approve(ReviewerId);

        timeOff.Update(
            startDate: new DateTime(2026, 12, 10),
            endDate: new DateTime(2026, 12, 12),
            isFullDay: true,
            type: EnumTimeOffType.SickLeave,
            reason: "Güncellendi",
            actorIsOwner: false,
            editorUserId: RequesterId);

        // Calisan duzenlemesi onayli kaydi tekrar onaya dusurur.
        Assert.Equal(EnumTimeOffStatus.Pending, timeOff.Status);
        Assert.True(timeOff.IsPending);
    }

    [Fact]
    public void Update_ByOwner_OnApproved_StaysApproved()
    {
        var timeOff = NewTimeOff();
        timeOff.Submit(requiresApproval: true, requestedByUserId: RequesterId);
        timeOff.Approve(ReviewerId);

        timeOff.Update(
            startDate: new DateTime(2026, 12, 10),
            endDate: new DateTime(2026, 12, 12),
            isFullDay: true,
            type: EnumTimeOffType.SickLeave,
            reason: "Yönetici düzenledi",
            actorIsOwner: true,
            editorUserId: ReviewerId);

        // Isletme sahibinin duzenlemesi onay gerektirmez.
        Assert.Equal(EnumTimeOffStatus.Approved, timeOff.Status);
        Assert.True(timeOff.IsApproved);
    }

    [Fact]
    public void Update_WithInvalidRange_Throws()
    {
        var timeOff = NewTimeOff();
        timeOff.Submit(requiresApproval: false, requestedByUserId: ReviewerId);

        Assert.Throws<DomainException>(() => timeOff.Update(
            startDate: new DateTime(2026, 12, 12),
            endDate: new DateTime(2026, 12, 10),
            isFullDay: true,
            type: EnumTimeOffType.Vacation,
            reason: null,
            actorIsOwner: true,
            editorUserId: ReviewerId));
    }

    private static EmployeeTimeOff NewTimeOff()
        => new(
            Guid.NewGuid(),
            EmployeeId,
            BusinessId,
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 3),
            isFullDay: true,
            EnumTimeOffType.Vacation,
            RequesterId,
            "İzin");
}
