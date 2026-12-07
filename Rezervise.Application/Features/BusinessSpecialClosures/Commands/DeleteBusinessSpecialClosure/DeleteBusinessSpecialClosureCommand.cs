using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.BusinessSpecialClosures.Commands.DeleteBusinessSpecialClosure
{
    /// <summary>İşletme kapanışını soft delete ile kaldırır.</summary>
    public class DeleteBusinessSpecialClosureCommand : IRequest<Result<Guid>>
    {
        public Guid Id { get; set; }
    }
}
