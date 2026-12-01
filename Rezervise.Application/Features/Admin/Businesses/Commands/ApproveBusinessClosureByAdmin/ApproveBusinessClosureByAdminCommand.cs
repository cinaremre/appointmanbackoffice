using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Admin.Businesses.Commands.ApproveBusinessClosureByAdmin
{
    /// <summary>
    /// Backoffice onayı: işletme sahibinin bekleyen kapatma talebini onaylar ve
    /// işletmeyi kapatır. Talep yoksa işlem reddedilir.
    /// </summary>
    public class ApproveBusinessClosureByAdminCommand : IRequest<Result<Guid>>
    {
        public Guid BusinessId { get; set; }

        /// <summary>Opsiyonel işlem gerekçesi; denetim kaydına yazılır.</summary>
        public string? Reason { get; set; }
    }
}
