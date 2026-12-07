using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.BusinessSpecialClosures.Queries.GetBusinessSpecialClosures
{
    /// <summary>
    /// İşletmenin özel kapanışlarını listeler. Opsiyonel tarih aralığında
    /// kesişen kapanışlar döner; aralık verilmezse tümü listelenir.
    /// </summary>
    public class GetBusinessSpecialClosuresQuery : IRequest<Result<List<BusinessSpecialClosureDto>>>
    {
        public Guid BusinessId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }
}
