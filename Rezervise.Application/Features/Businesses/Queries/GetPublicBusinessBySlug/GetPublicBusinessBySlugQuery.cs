using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Businesses.Queries.GetPublicBusinessBySlug
{
    /// <summary>
    /// Slug üzerinden herkese açık işletme profilini getirir.
    /// Yetki gerektirmez; yalnızca aktif, onaylı ve silinmemiş işletmeler döner.
    /// </summary>
    public class GetPublicBusinessBySlugQuery : IRequest<Result<PublicBusinessProfileDto>>
    {
        /// <summary>İşletmenin benzersiz web adresi (slug).</summary>
        public string Slug { get; set; } = string.Empty;
    }
}
