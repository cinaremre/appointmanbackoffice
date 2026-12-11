using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Tests.Domain;

/// <summary>
/// Abonelik modülü domain kuralları: para yuvarlama, fiyat geçerliliği,
/// trial/iptal/askı durumları, ödeme ve iade kayıtları.
/// </summary>
public class SubscriptionDomainTests
{
    private static readonly DateTime Now = new(2026, 3, 10, 9, 0, 0, DateTimeKind.Utc);

    // ===== Money =====

    [Theory]
    [InlineData(10.005, 10.01)]
    [InlineData(10.004, 10.00)]
    [InlineData(0.125, 0.13)]
    public void Round_ShouldUseAwayFromZeroAndTwoDecimals(double value, double expected)
    {
        Assert.Equal((decimal)expected, Money.Round((decimal)value));
    }

    [Fact]
    public void GrossAndNet_ShouldBeConsistent()
    {
        var gross = Money.GrossFromNet(100m, 20m);

        Assert.Equal(120m, gross);
        Assert.Equal(20m, Money.VatFromGross(gross, 20m));
        Assert.Equal(100m, Money.NetFromGross(gross, 20m));
    }

    // ===== SubscriptionPlanPrice =====

    [Fact]
    public void PlanPrice_ShouldComputeGrossFromNetAndValidateValidity()
    {
        var price = new SubscriptionPlanPrice(
            Guid.NewGuid(), EnumBillingPeriod.Monthly, 249.99m, 20m, Now);

        Assert.Equal(249.99m, price.NetAmount);
        Assert.Equal(50.00m, Money.Round(price.GrossAmount - price.NetAmount));
        Assert.Equal(299.99m, price.GrossAmount);
        Assert.True(price.IsValidAt(Now));
        Assert.False(price.IsValidAt(Now.AddMonths(-1)));

        price.SetValidity(Now, Now.AddMonths(1));
        Assert.True(price.IsValidAt(Now.AddDays(10)));
        Assert.False(price.IsValidAt(Now.AddMonths(1)));
    }

    [Fact]
    public void PlanPrice_ShouldRejectInvertedValidity()
    {
        var price = new SubscriptionPlanPrice(
            Guid.NewGuid(), EnumBillingPeriod.Monthly, 100m, 20m, Now);

        Assert.Throws<DomainException>(() => price.SetValidity(Now.AddDays(5), Now));
    }

    // ===== BusinessSubscription =====

    [Fact]
    public void StartTrial_ShouldEnableAccessUntilTrialEnds()
    {
        var subscription = new BusinessSubscription(
            Guid.NewGuid(), Guid.NewGuid(), Now, billingPeriod: EnumBillingPeriod.Monthly);

        subscription.StartTrial(Now.AddDays(14));

        Assert.Equal(EnumSubscriptionStatus.Trial, subscription.Status);
        Assert.Equal(Now.AddDays(14), subscription.TrialEndsAt);
        Assert.True(subscription.IsActiveAt(Now.AddDays(13)));
        Assert.False(subscription.IsActiveAt(Now.AddDays(15)));
    }

    [Fact]
    public void ExtendTrial_ShouldOnlyWorkForTrialAndMoveEnd()
    {
        var subscription = new BusinessSubscription(Guid.NewGuid(), Guid.NewGuid(), Now);
        subscription.StartTrial(Now.AddDays(14));

        subscription.ExtendTrial(Now.AddDays(44));

        Assert.Equal(Now.AddDays(44), subscription.TrialEndsAt);

        var active = new BusinessSubscription(Guid.NewGuid(), Guid.NewGuid(), Now);
        active.Activate(Now, Now.AddMonths(1));
        Assert.Throws<DomainException>(() => active.ExtendTrial(Now.AddDays(60)));
    }

    [Fact]
    public void Cancel_ShouldKeepAccessUntilEffectiveDate()
    {
        var subscription = new BusinessSubscription(Guid.NewGuid(), Guid.NewGuid(), Now);
        subscription.Activate(Now, Now.AddMonths(1));

        subscription.Cancel(Now, Now.AddMonths(1));

        Assert.Equal(EnumSubscriptionStatus.Cancelled, subscription.Status);
        Assert.False(subscription.AutoRenew);
        Assert.True(subscription.IsActiveAt(Now.AddDays(10)));
        Assert.False(subscription.IsActiveAt(Now.AddMonths(1)));
    }

    [Fact]
    public void SuspendAndResume_ShouldPreserveTrialState()
    {
        var subscription = new BusinessSubscription(Guid.NewGuid(), Guid.NewGuid(), Now);
        subscription.StartTrial(Now.AddDays(30));

        subscription.Suspend(Now.AddDays(5));
        Assert.False(subscription.IsActiveAt(Now.AddDays(6)));

        subscription.Resume(Now.AddDays(7));

        Assert.Equal(EnumSubscriptionStatus.Trial, subscription.Status);
        Assert.True(subscription.IsActiveAt(Now.AddDays(8)));
    }

    [Fact]
    public void LockPrice_ShouldKeepAmountsUntilPeriodEnd()
    {
        var subscription = new BusinessSubscription(Guid.NewGuid(), Guid.NewGuid(), Now);
        subscription.Activate(Now, Now.AddMonths(1));

        subscription.LockPrice(Guid.NewGuid(), 100m, 20m, 120m, "TRY", Now, Now.AddMonths(1));

        Assert.Equal(100m, subscription.LockedNetAmount);
        Assert.Equal(120m, subscription.LockedGrossAmount);
        Assert.Equal(Now.AddMonths(1), subscription.PriceLockedUntil);
    }

    // ===== SubscriptionPayment =====

    private static SubscriptionPayment NewPayment(decimal net = 100m, decimal vat = 20m, decimal gross = 120m)
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            net,
            vat,
            gross,
            "TRY",
            EnumBillingPeriod.Monthly,
            Now,
            Now.AddMonths(1),
            "Masterpass");

    [Fact]
    public void MarkPaid_ShouldQueueInvoice()
    {
        var payment = NewPayment();

        payment.MarkPaid("tx-1", Now);

        Assert.Equal(EnumSubscriptionPaymentStatus.Paid, payment.Status);
        Assert.Equal(EnumInvoiceStatus.Pending, payment.InvoiceStatus);
        Assert.Equal(20m, payment.VatAmount);
    }

    [Fact]
    public void CreateRefund_ShouldCreateNegativeNetMirrorAndUpdateOriginal()
    {
        var payment = NewPayment();
        payment.MarkPaid("tx-1", Now);

        var refund = SubscriptionPayment.CreateRefund(payment, 60m, Now.AddDays(2));

        Assert.True(refund.IsRefund);
        Assert.Equal(payment.Id, refund.RefersToPaymentId);
        Assert.Equal(60m, refund.GrossAmount);
        Assert.Equal(50m, refund.NetAmount);
        Assert.Equal(EnumSubscriptionPaymentStatus.PartiallyRefunded, payment.Status);
    }

    [Fact]
    public void CreateRefund_ShouldRejectMonthlyFullRefundOverOriginal()
    {
        var payment = NewPayment();
        payment.MarkPaid("tx-1", Now);

        Assert.Throws<DomainException>(
            () => SubscriptionPayment.CreateRefund(payment, 121m, Now));
    }

    // ===== SubscriptionTrialExtension =====

    [Fact]
    public void TrialExtension_ShouldRequireReasonAndPositiveDays()
    {
        Assert.Throws<DomainException>(() => new SubscriptionTrialExtension(
            Guid.NewGuid(), Guid.NewGuid(), Now, Now.AddDays(14), 14, " ", Guid.NewGuid()));

        Assert.Throws<DomainException>(() => new SubscriptionTrialExtension(
            Guid.NewGuid(), Guid.NewGuid(), Now, Now.AddDays(14), 0, "Uzatma", Guid.NewGuid()));
    }
}
