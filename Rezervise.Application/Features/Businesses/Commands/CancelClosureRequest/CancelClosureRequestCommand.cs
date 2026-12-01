using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Businesses.Commands.CancelClosureRequest
{
    /// <summary>
    /// İşletme sahibinin, backoffice onayı bekleyen kapatma talebinden
    /// vazgeçmesini sağlar. Talep yoksa işlem idempotenttir.
    /// </summary>
    public class CancelClosureRequestCommand : IRequest<Result<Guid>>
    {
        public Guid BusinessId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }

        public string? CancelledBy { get; set; }
    }
}
