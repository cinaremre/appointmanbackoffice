using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Businesses.Queries.GetPublicBusinessBySlug
{
    /// <summary>
    /// Anonim slug sorgusu. Yetki kontrolü yoktur; yalnızca IsActive,
    /// IsApproved ve silinmemiş işletmeler için public profil döner.
    /// Bulunamayan veya herkese açık olmayan işletmeler NotFound döner.
    /// </summary>
    public class GetPublicBusinessBySlugQueryHandler
        : IRequestHandler<GetPublicBusinessBySlugQuery, Result<PublicBusinessProfileDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Service> _serviceRepository;
        private readonly PublicUrlOptions _publicUrl;

        public GetPublicBusinessBySlugQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<Service> serviceRepository,
            PublicUrlOptions? publicUrl = null)
        {
            _businessRepository = businessRepository;
            _serviceRepository = serviceRepository;
            _publicUrl = publicUrl ?? new PublicUrlOptions();
        }

        public async Task<Result<PublicBusinessProfileDto>> Handle(
            GetPublicBusinessBySlugQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var slug = (request.Slug ?? string.Empty).Trim().Trim('/').ToLowerInvariant();

                if (string.IsNullOrWhiteSpace(slug))
                    return Result<PublicBusinessProfileDto>.Failure(
                        Error.NotFound("İşletme", slug));

                var businesses = await _businessRepository.FindAsync(
                    b => b.Slug == slug &&
                         b.IsActive &&
                         b.IsApproved &&
                         !b.IsDeleted,
                    cancellationToken);

                var business = businesses.FirstOrDefault();
                if (business is null)
                    return Result<PublicBusinessProfileDto>.Failure(
                        Error.NotFound("İşletme", slug));

                var services = await _serviceRepository.FindAsync(
                    s => s.BusinessId == business.Id && s.IsActive && !s.IsDeleted,
                    cancellationToken);

                var dto = new PublicBusinessProfileDto
                {
                    Id = business.Id,
                    BusinessName = business.Name,
                    Slug = business.Slug,
                    PublicUrl = _publicUrl.BuildUrl(business.Slug),
                    Description = business.Description,
                    BusinessType = business.BusinessType,
                    Address = business.Address?.GetFullAddress() ?? string.Empty,
                    PhoneNumber = business.PhoneNumber?.Value ?? string.Empty,
                    Email = business.Email?.Value,
                    WebsiteUrl = business.WebsiteUrl,
                    LogoUrl = business.LogoUrl,
                    Rating = business.Rating,
                    TotalReviews = business.TotalReviews,
                    Services = services
                        .OrderBy(s => s.Name)
                        .Select(s => new PublicBusinessServiceDto
                        {
                            Id = s.Id,
                            Name = s.Name,
                            Price = s.Price?.Amount,
                            DurationMinutes = s.DurationInMinutes
                        })
                        .ToList()
                };

                return Result<PublicBusinessProfileDto>.Success(dto);
            }
            catch (Exception ex)
            {
                return Result<PublicBusinessProfileDto>.Failure(
                    Error.Internal("İşletme bilgileri getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
