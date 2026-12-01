using Rezervise.Domain.Enums;

namespace Rezervise.Domain.Events.Business
{
    /// <summary>
    /// İşletme sahibi, onay bekleyen kapatma talebinden vazgeçtiğinde yayınlanır.
    /// </summary>
    public class BusinessClosureRequestCancelledEvent : BusinessEventBase
    {
        public string? CancelledBy { get; }

        public BusinessClosureRequestCancelledEvent(
            Guid businessId,
            string businessName,
            Guid ownerId,
            EnumBusinessType businessType,
            string? cancelledBy = null) : base(businessId, businessName, ownerId, businessType)
        {
            CancelledBy = cancelledBy;
        }
    }
}
