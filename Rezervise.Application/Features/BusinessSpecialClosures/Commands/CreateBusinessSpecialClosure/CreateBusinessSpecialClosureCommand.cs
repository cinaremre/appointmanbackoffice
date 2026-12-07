using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.BusinessSpecialClosures.Commands.CreateBusinessSpecialClosure
{
    /// <summary>
    /// İşletmeye tarih aralığı bazlı özel kapanış ekler. Tam gün kapanışta
    /// saat alanları yok sayılır; saatlik kapanışta başlangıç/bitiş zorunludur.
    /// </summary>
    public class CreateBusinessSpecialClosureCommand : IRequest<Result<Guid>>
    {
        public Guid BusinessId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsFullDay { get; set; }
        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }
        public string? Reason { get; set; }
    }
}
