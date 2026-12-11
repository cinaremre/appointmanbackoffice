namespace Rezervise.Domain.Enums
{
    /// <summary>Abonelik ödemesinin durumu.</summary>
    public enum EnumSubscriptionPaymentStatus
    {
        Pending = 0,
        Paid = 1,
        Failed = 2,
        Refunded = 3,
        PartiallyRefunded = 4
    }
}
