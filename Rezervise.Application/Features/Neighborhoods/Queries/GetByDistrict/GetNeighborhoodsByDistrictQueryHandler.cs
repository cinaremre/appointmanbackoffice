using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Neighborhoods.Queries.GetByDistrict
{
    /// <summary>
    /// Bir ilçeye bağlı tüm mahalleleri semt ayrımı yapmadan getirir.
    /// Mahalleler ilçeye doğrudan bağlıdır; semt (locality) opsiyoneldir.
    /// Böylece istemci önce semt listesini, sonra her semt için mahalle
    /// listesini çağırmak zorunda kalmaz; semti olmayan mahalleler de döner.
    /// </summary>
    public class GetNeighborhoodsByDistrictQueryHandler
        : IRequestHandler<GetNeighborhoodsByDistrictQuery, Result<List<NeighborhoodDto>>>
    {
        private readonly IRepository<District> _districtRepository;
        private readonly IRepository<Neighborhood> _neighborhoodRepository;

        public GetNeighborhoodsByDistrictQueryHandler(
            IRepository<District> districtRepository,
            IRepository<Neighborhood> neighborhoodRepository)
        {
            _districtRepository = districtRepository;
            _neighborhoodRepository = neighborhoodRepository;
        }

        public async Task<Result<List<NeighborhoodDto>>> Handle(
            GetNeighborhoodsByDistrictQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (request.DistrictId <= 0)
                    return Result<List<NeighborhoodDto>>.Failure(
                        Error.BusinessRule("İlçe ID geçersiz."));

                // 1. İlçeyi doğrula
                var districts = await _districtRepository.FindAsync(
                    d => d.Id == request.DistrictId,
                    cancellationToken);

                if (districts.Count == 0)
                    return Result<List<NeighborhoodDto>>.Failure(
                        Error.NotFound("İlçe", request.DistrictId.ToString()));

                // 2. İlçeye doğrudan bağlı mahalleler (semt zorunlu değil)
                var neighborhoods = await _neighborhoodRepository.FindAsync(
                    n => n.DistrictId == request.DistrictId,
                    cancellationToken);

                // 3. Aktif filtreleme
                var filtered = neighborhoods.AsEnumerable();
                if (request.OnlyActive.HasValue && request.OnlyActive.Value)
                    filtered = filtered.Where(n => n.IsActive);

                // 4. DTO'ya dönüştür. localityId null ise mahallenin semti yoktur.
                var dtos = filtered
                    .OrderBy(n => n.Name)
                    .Select(n => new NeighborhoodDto
                    {
                        Id = n.Id,
                        Name = n.Name,
                        DistrictId = n.DistrictId,
                        LocalityId = n.LocalityId,
                        IsActive = n.IsActive
                    })
                    .ToList();

                return Result<List<NeighborhoodDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<NeighborhoodDto>>.Failure(
                    Error.Internal("Mahalleler getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
