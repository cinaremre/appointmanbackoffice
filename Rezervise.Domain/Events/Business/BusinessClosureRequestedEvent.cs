using Rezervise.Domain.Enums;

namespace Rezervise.Domain.Events.Business
{
    /// <summary>
    /// İşletme sahibi kapatma talebi oluşturduğunda yayınlanır. İşletme bu
    /// aşamada kapanmaz; talep backoffice onayına düşer.
    /// </summary>
    public class BusinessClosureRequestedEvent : BusinessEventBase
    {
        public string? RequestedBy { get; }
        public string? Reason { get; }

        public BusinessClosureRequestedEvent(
            Guid businessId,
            string businessName,
            Guid ownerId,
            EnumBusinessType businessType,
            string? requestedBy = null,
            string? reason = null) : base(businessId, businessName, ownerId, businessType)
        {
            RequestedBy = requestedBy;
            Reason = reason;
        }
    }
}
