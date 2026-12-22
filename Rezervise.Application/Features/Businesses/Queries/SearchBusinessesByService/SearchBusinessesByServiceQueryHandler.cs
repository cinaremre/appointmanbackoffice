using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Helpers;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;
using System.Linq.Expressions;

namespace Rezervise.Application.Features.Businesses.Queries.SearchBusinessesByService
{
    public class SearchBusinessesByServiceQueryHandler
        : IRequestHandler<SearchBusinessesByServiceQuery, Result<List<BusinessDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Service> _serviceRepository;
        private readonly IRepository<ServiceCategory> _serviceCategoryRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<City> _cityRepository;
        private readonly IRepository<BusinessCategory> _businessCategoryRepository;
        private readonly PublicUrlOptions _publicUrl;

        public SearchBusinessesByServiceQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<Service> serviceRepository,
            IRepository<ServiceCategory> serviceCategoryRepository,
            IRepository<User> userRepository,
            IRepository<City> cityRepository,
            IRepository<BusinessCategory> businessCategoryRepository,
            PublicUrlOptions? publicUrl = null)
        {
            _businessRepository = businessRepository;
            _serviceRepository = serviceRepository;
            _serviceCategoryRepository = serviceCategoryRepository;
            _userRepository = userRepository;
            _cityRepository = cityRepository;
            _businessCategoryRepository = businessCategoryRepository;
            _publicUrl = publicUrl ?? new PublicUrlOptions();
        }

        public async Task<Result<List<BusinessDto>>> Handle(
            SearchBusinessesByServiceQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                // 1. Hizmet filtresi var mi?
                var hasServiceFilter = request.ServiceCategoryId.HasValue ||
                                       !string.IsNullOrWhiteSpace(request.ServiceSearchTerm);

                List<Guid>? matchingBusinessIds = null;

                // 2. Hizmet filtresi varsa service'leri bul
                if (hasServiceFilter)
                {
                    Expression<Func<Service, bool>> servicePredicate = s =>
                        s.IsActive && !s.IsDeleted;

                    // 2.1. Kategori filtresi
                    if (request.ServiceCategoryId.HasValue)
                    {
                        var categoryId = request.ServiceCategoryId.Value;
                        var category = await _serviceCategoryRepository.GetByIdAsync(categoryId, cancellationToken);

                        if (category is null)
                            return Result<List<BusinessDto>>.Failure(
                                Error.NotFound("Kategori", categoryId.ToString()));

                        // Kategori leaf ise sadece bu kategoriyi, değilse tüm alt kategorileri al
                        if (category.IsLeaf())
                        {
                            servicePredicate = servicePredicate.AndAlso(s =>
                                s.ServiceCategoryId == categoryId);
                        }
                        else
                        {
                            var descendantIds = category.GetAllDescendants()
                                .Select(c => c.Id)
                                .Append(categoryId)
                                .ToList();

                            servicePredicate = servicePredicate.AndAlso(s =>
                                descendantIds.Contains(s.ServiceCategoryId));
                        }
                    }

                    // 2.2. Arama terimi
                    if (!string.IsNullOrWhiteSpace(request.ServiceSearchTerm))
                    {
                        var term = request.ServiceSearchTerm.Trim().ToLower();
                        servicePredicate = servicePredicate.AndAlso(s =>
                            s.Name.ToLower().Contains(term) ||
                            (s.Description != null && s.Description.ToLower().Contains(term)));
                    }

                    // 2.3. Hizmetleri getir
                    var services = await _serviceRepository.FindAsync(servicePredicate, cancellationToken);

                    if (!services.Any())
                        return Result<List<BusinessDto>>.Success(new List<BusinessDto>());

                    // 2.4. Bu hizmetleri veren işletmeleri bul
                    matchingBusinessIds = services
                        .Select(s => s.BusinessId)
                        .Distinct()
                        .ToList();
                }

                // 3. İşletme filtresi — görünürlüğün tek kapısı backoffice onayıdır.
                //    Onay bekleyen işletmeler arama sonuçlarında görünmez.
                Expression<Func<Business, bool>> businessPredicate = b =>
                    b.IsActive &&
                    b.IsApproved &&
                    !b.IsDeleted;

                // 3.0. Birleştirilmiş arama: işletme adı, hizmet adı veya şehir adı (OR).
                //      Address bir value object öldüğü ve City navigasyonu içermediği için
                //      şehir adı önce ID'ye çözülür, ardından Address.CityId ile filtrelenir.
                var searchMatchedIds = new List<Guid>();
                var resolvedCityIds = new List<int>();

                if (!string.IsNullOrWhiteSpace(request.SearchTerm))
                {
                    var term = request.SearchTerm.Trim().ToLower();

                    // 3.0.1. İşletme adı
                    var businessesByName = await _businessRepository.FindAsync(
                        b => b.Name.ToLower().Contains(term), cancellationToken);

                    foreach (var business in businessesByName)
                        searchMatchedIds.Add(business.Id);

                    // 3.0.2. Hizmet adı veya açıklaması
                    var servicesByTerm = await _serviceRepository.FindAsync(
                        s => s.IsActive && !s.IsDeleted &&
                             (s.Name.ToLower().Contains(term) ||
                              (s.Description != null && s.Description.ToLower().Contains(term))),
                        cancellationToken);

                    foreach (var service in servicesByTerm)
                        searchMatchedIds.Add(service.BusinessId);

                    // 3.0.3. Şehir adı (SearchName normalize edilmiş alandır)
                    var citiesByTerm = await _cityRepository.FindAsync(
                        c => c.Name.ToLower().Contains(term) ||
                             c.SearchName.Contains(term),
                        cancellationToken);

                    resolvedCityIds = citiesByTerm.Select(c => c.Id).ToList();

                    if (resolvedCityIds.Count > 0)
                    {
                        var cityIds = resolvedCityIds;
                        var businessesByCity = await _businessRepository.FindAsync(
                            b => cityIds.Contains(b.Address.CityId), cancellationToken);

                        foreach (var business in businessesByCity)
                            searchMatchedIds.Add(business.Id);
                    }

                    // Hiçbir alanla eşleşme yoksa erken çıkış.
                    if (searchMatchedIds.Count == 0)
                        return Result<List<BusinessDto>>.Success(new List<BusinessDto>());

                    var matchedIds = searchMatchedIds.Distinct().ToList();
                    businessPredicate = businessPredicate.AndAlso(b => matchedIds.Contains(b.Id));
                }

                // 3.1. İşletme ID'leri (hizmet filtresinden)
                if (matchingBusinessIds != null)
                {
                    var ids = matchingBusinessIds;
                    businessPredicate = businessPredicate.AndAlso(b =>
                        ids.Contains(b.Id));
                }

                // 3.2. İşletme kategorisi (kök kategori + alt kategoriler + işletme tipi)
                if (request.BusinessCategoryId.HasValue)
                {
                    var businessCategoryId = request.BusinessCategoryId.Value;
                    var categories = await _businessCategoryRepository.FindAsync(
                        c => !c.IsDeleted, cancellationToken);

                    var (categoryIds, businessType) = BusinessCategoryResolver.Resolve(businessCategoryId, categories);

                    if (categoryIds.Count == 0)
                        return Result<List<BusinessDto>>.Failure(
                            Error.NotFound("Kategori", businessCategoryId.ToString()));

                    var resolvedIds = categoryIds;
                    if (businessType.HasValue)
                    {
                        var resolvedType = businessType.Value;
                        businessPredicate = businessPredicate.AndAlso(b =>
                            (b.CategoryId.HasValue && resolvedIds.Contains(b.CategoryId.Value)) ||
                            b.BusinessType == resolvedType);
                    }
                    else
                    {
                        businessPredicate = businessPredicate.AndAlso(b =>
                            b.CategoryId.HasValue && resolvedIds.Contains(b.CategoryId.Value));
                    }
                }

                // 3.3. Konum çözümleme: istekte gelen değer varsa o kullanılır ve ASLA ezilmez.
                //      İstekte konum gelmediyse kullanıcının kayıtlı adresi devreye girer.
                var cityId = request.CityId;
                var districtId = request.DistrictId;

                if (!cityId.HasValue && !districtId.HasValue && request.CurrentUserId.HasValue)
                {
                    var users = await _userRepository.FindAsync(
                        u => u.Id == request.CurrentUserId.Value, cancellationToken);

                    var user = users.FirstOrDefault();
                    if (user is not null)
                    {
                        cityId = user.CityId;
                        districtId = user.DistrictId;
                    }
                }

                // Şehir adıyla yapılan arama da konum sayılır: resolvedCityIds doluysa 400 dönülmez.
                if (!cityId.HasValue && !districtId.HasValue && resolvedCityIds.Count == 0)
                    return Result<List<BusinessDto>>.Failure(
                        Error.BusinessRule("Arama için şehir veya ilçe bilgisi gereklidir."));

                if (cityId.HasValue)
                {
                    businessPredicate = businessPredicate.AndAlso(b =>
                        b.Address.CityId == cityId.Value);
                }
                else if (!districtId.HasValue && resolvedCityIds.Count > 0)
                {
                    // Şehir adı yazıldığında çözülen ID'ler konum kriteri olarak kullanılır.
                    // Açıkça il/ilçe verilmişse bu dal devreye girmez, çakışan filtre oluşmaz.
                    var cityIdsForFilter = resolvedCityIds;
                    businessPredicate = businessPredicate.AndAlso(b =>
                        cityIdsForFilter.Contains(b.Address.CityId));
                }

                // 3.4. İlçe (opsiyonel)
                if (districtId.HasValue)
                {
                    businessPredicate = businessPredicate.AndAlso(b =>
                        b.Address.DistrictId == districtId.Value);
                }

                // 3.5. Locality (opsiyonel)
                if (request.LocalityId.HasValue)
                {
                    businessPredicate = businessPredicate.AndAlso(b =>
                        b.Address.LocalityId == request.LocalityId.Value);
                }

                // 3.6. Mahalle (opsiyonel)
                if (request.NeighborhoodId.HasValue)
                {
                    businessPredicate = businessPredicate.AndAlso(b =>
                        b.Address.NeighborhoodId == request.NeighborhoodId.Value);
                }

                // 4. İşletmeleri getir
                var businesses = await _businessRepository.FindAsync(businessPredicate, cancellationToken);

                // 5. Sıralama ve sayfalama
                var pagedBusinesses = businesses
                    .OrderByDescending(b => b.Rating)
                    .ThenBy(b => b.Name)
                    .Skip((request.PageNumber - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .ToList();

                // 6. DTO'ya dönüştür
                var dtos = pagedBusinesses.Select(b => new BusinessDto
                {
                    Id = b.Id,
                    Name = b.Name,
                    Slug = b.Slug,
                    PublicUrl = _publicUrl.BuildUrl(b.Slug),
                    Description = b.Description,
                    BusinessType = b.BusinessType,
                    Address = b.Address?.GetFullAddress() ?? string.Empty,
                    PhoneNumber = b.PhoneNumber?.Value ?? string.Empty,
                    Email = b.Email?.Value ?? string.Empty,
                    WebsiteUrl = b.WebsiteUrl,
                    LogoUrl = b.LogoUrl,
                    IsActive = b.IsActive,
                    IsVerified = b.IsVerified,
                    IsApproved = b.IsApproved,
                    Rating = b.Rating,
                    TotalReviews = b.TotalReviews,
                    OwnerId = b.OwnerId,
                    CreatedAt = b.CreatedAt
                }).ToList();

                return Result<List<BusinessDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<BusinessDto>>.Failure(
                    Error.Internal("İşletmeler aranırken bir hata oluştu.", ex.Message));
            }
        }
    }
}