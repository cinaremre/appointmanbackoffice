using Rezervise.Application.Features.Capacity;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

public class CapacityTests
{
    private static readonly DateTime Start = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void LastMinuteRule_RespectsLimitsAndLocalTime()
    {
        var rule = new PriceRule { DiscountValue = 20, LeadTimeMax = 180, TimeFrom = new(13, 0), TimeTo = new(15, 0), MaxUses = 1 };
        bool Matches(int minutes) => rule.Matches(Guid.Empty, Guid.Empty, Start, Start.AddHours(3), Start.AddMinutes(-minutes));
        Assert.False(Matches(181));
        Assert.True(Matches(180));
        Assert.Equal(20m, rule.Discount(100m));
        rule.Apply();
        Assert.False(Matches(30));
        Assert.Throws<DomainException>(rule.Apply);
        Assert.False(new PriceRule { DiscountValue = 101 }.Valid);
        Assert.Equal(100, new PriceRule { DiscountType = "Fixed", DiscountValue = 150 }.Discount(100));
    }

    [Fact]
    public void GroupSnapshot_IsImmutable()
    {
        var a = new Appointment();
        a.Snapshot(100, "TRY", 3, new PriceRule { DiscountValue = 20 }, null);
        Assert.Equal(240, a.FinalPrice);
        Assert.Equal(60, a.DiscountAmount);
        Assert.Throws<DomainException>(() => a.Snapshot(50, "TRY", 1, null, null));
    }

    [Fact]
    public void ResourcePeak_AdjacentSlotsDoNotOverlap()
    {
        Assert.Equal(4, BookingCapacity.Peak([(Start, Start.AddHours(1), 3), (Start.AddHours(1), Start.AddHours(2), 4)]));
        Assert.Equal(7, BookingCapacity.Peak([(Start, Start.AddHours(1), 3), (Start.AddMinutes(50), Start.AddHours(2), 4)]));
    }

    [Fact]
    public void Queue_RequiresCallBeforeCompletion()
    {
        var entry = new WalkInEntry { JoinedAt = Start };
        Assert.False(entry.Advance("complete", Start));
        Assert.True(entry.Advance("call", Start.AddMinutes(5)));
        Assert.True(entry.Advance("complete", Start.AddMinutes(10)));
        Assert.False(entry.Advance("cancel", Start.AddMinutes(12)));
    }

    [Fact]
    public void MonthlySeries_AnchorsToFirstDayAndIsBounded()
    {
        var series = new RecurringAppointmentSeries { StartsAt = new DateTime(2027, 1, 31), Frequency = "Monthly", Occurrences = 15 };
        Assert.Equal(12, series.Slots().Count());
        Assert.Equal(28, series.Slots().ElementAt(1).Day);
        Assert.Equal(31, series.Slots().ElementAt(2).Day);
    }

    [Fact]
    public void Confirmation_ExpiresAtBoundaryAndIsSingleUse()
    {
        var token = new ConfirmationToken { ExpiresAt = Start.AddHours(48) };
        Assert.True(token.Redeem(Start));
        Assert.False(token.Redeem(Start));
        Assert.False(new ConfirmationToken { ExpiresAt = Start }.Redeem(Start));
    }

    [Fact]
    public void Gaps_DoNotDoubleCountOverlappingSlotsOrEmployeeBuffer()
    {
        var first = new Opening(Guid.NewGuid(),"A",Guid.NewGuid(),"B",Start,Start.AddMinutes(30),90,"TRY",0);
        var same = first with { Candidates = 2 };
        var second = first with { Start=Start.AddMinutes(30), End=Start.AddMinutes(60) };
        var other = first with { EmployeeId = Guid.NewGuid() };
        Assert.Equal(3,OverviewHandler.Pick([first,same,second,other]).Count);
        var buffered = OverviewHandler.Pick([first,same,second,other],5);
        Assert.Equal(2,buffered.Count);
        Assert.Contains(same,buffered);
        Assert.DoesNotContain(first,buffered);
    }

    [Fact]
    public void Reliability_IsBoundedAndInformational()
    {
        var missed = TestData.NewAppointment(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Start, EnumAppointmentStatus.NoShow);
        Assert.True(Reliability.Calculate([], true).Score < Reliability.Calculate([], false).Score);
        Assert.Equal(0, Reliability.Calculate(Enumerable.Repeat(missed, 10), false).Score);
        Assert.Equal(33.33m, ReportHandler.Ratio(1, 3));
        Assert.Equal(0, ReportHandler.Ratio(1, 0));
    }
}
