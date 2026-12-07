using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.BusinessSpecialClosures.Commands.UpdateBusinessSpecialClosure
{
    /// <summary>Var olan işletme kapanışını günceller.</summary>
    public class UpdateBusinessSpecialClosureCommand : IRequest<Result<Guid>>
    {
        public Guid Id { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsFullDay { get; set; }
        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }
        public string? Reason { get; set; }
    }
}
