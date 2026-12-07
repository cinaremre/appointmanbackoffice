using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Tests.Application;

/// <summary>
/// Özel çalışma saati onay akışı: izin akışıyla aynı durum makinesini
/// kullanır. Onay şartı olmayan kayıt doğrudan onaylı başlar; onaylı
/// kaydı çalışan düzenlerse tekrar onaya düşer.
/// </summary>
public class SpecialWorkingHourApprovalTests
{
    private static readonly Guid EmployeeId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid ReviewerId = Guid.NewGuid();

    [Fact]
    public void Submit_WithApprovalRequired_StartsPending()
    {
        var item = NewSpecialHour();

        item.Submit(requiresApproval: true, requestedByUserId: EmployeeId);

        Assert.Equal(EnumApprovalStatus.Pending, item.Status);
        Assert.True(item.IsPending);
        Assert.False(item.IsApproved);
        Assert.True(item.RequiresApproval);
        Assert.Equal(EmployeeId, item.RequestedByUserId);
    }

    [Fact]
    public void Submit_WithoutApprovalRequired_StartsApproved()
    {
        var item = NewSpecialHour();

        item.Submit(requiresApproval: false, requestedByUserId: OwnerId);

        Assert.Equal(EnumApprovalStatus.Approved, item.Status);
        Assert.True(item.IsApproved);
    }

    [Fact]
    public void Approve_PendingBecomesApproved_AndRecordsReviewer()
    {
        var item = NewSpecialHour();
        item.Submit(requiresApproval: true, requestedByUserId: EmployeeId);

        item.Approve(ReviewerId);

        Assert.Equal(EnumApprovalStatus.Approved, item.Status);
        Assert.Equal(ReviewerId, item.ReviewedByUserId);
        Assert.NotNull(item.ReviewedAt);
    }

    [Fact]
    public void Reject_PendingBecomesRejected_WithReason()
    {
        var item = NewSpecialHour();
        item.Submit(requiresApproval: true, requestedByUserId: EmployeeId);

        item.Reject(ReviewerId, "Vardiya çakışması");

        Assert.Equal(EnumApprovalStatus.Rejected, item.Status);
        Assert.Equal("Vardiya çakışması", item.RejectionReason);
        Assert.Equal(ReviewerId, item.ReviewedByUserId);
    }

    [Fact]
    public void Reject_WithEmptyReason_Throws()
    {
        var item = NewSpecialHour();
        item.Submit(requiresApproval: true, requestedByUserId: EmployeeId);

        Assert.Throws<DomainException>(() => item.Reject(ReviewerId, "  "));
    }

    [Fact]
    public void Approve_WhenNotPending_Throws()
    {
        var item = NewSpecialHour();
        item.Submit(requiresApproval: false, requestedByUserId: OwnerId);

        Assert.Throws<DomainException>(() => item.Approve(ReviewerId));
    }

    [Fact]
    public void Update_ByEmployee_OnApproved_ReturnsToPending()
    {
        var item = NewSpecialHour();
        item.Submit(requiresApproval: true, requestedByUserId: EmployeeId);
        item.Approve(ReviewerId);

        item.Update(
            date: new DateTime(2026, 12, 20),
            startTime: TimeSpan.FromHours(10),
            endTime: TimeSpan.FromHours(14),
            isClosed: false,
            actorIsOwner: false,
            editorUserId: EmployeeId);

        // Calisan duzenlemesi onayli kaydi tekrar onaya dusurur.
        Assert.Equal(EnumApprovalStatus.Pending, item.Status);
    }

    [Fact]
    public void Update_ByOwner_OnApproved_StaysApproved()
    {
        var item = NewSpecialHour();
        item.Submit(requiresApproval: true, requestedByUserId: EmployeeId);
        item.Approve(ReviewerId);

        item.Update(
            date: new DateTime(2026, 12, 20),
            startTime: TimeSpan.FromHours(10),
            endTime: TimeSpan.FromHours(14),
            isClosed: false,
            actorIsOwner: true,
            editorUserId: ReviewerId);

        // Isletme sahibinin duzenlemesi onay gerektirmez.
        Assert.Equal(EnumApprovalStatus.Approved, item.Status);
    }

    [Fact]
    public void Update_WithInvalidTimeRange_Throws()
    {
        var item = NewSpecialHour();
        item.Submit(requiresApproval: false, requestedByUserId: OwnerId);

        Assert.Throws<DomainException>(() => item.Update(
            date: new DateTime(2026, 12, 21),
            startTime: TimeSpan.FromHours(16),
            endTime: TimeSpan.FromHours(9),
            isClosed: false,
            actorIsOwner: true,
            editorUserId: ReviewerId));
    }

    private static EmployeeSpecialWorkingHour NewSpecialHour()
        => new(
            EmployeeId,
            new DateTime(2026, 12, 15),
            TimeSpan.FromHours(9),
            TimeSpan.FromHours(18));
}
