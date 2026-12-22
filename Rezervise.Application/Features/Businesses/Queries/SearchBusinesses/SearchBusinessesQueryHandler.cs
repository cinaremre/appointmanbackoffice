using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Helpers;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;
using System.Linq.Expressions;

namespace Rezervise.Application.Features.Businesses.Queries.SearchBusinesses
{
    public class SearchBusinessesQueryHandler : IRequestHandler<SearchBusinessesQuery, Result<List<BusinessDto>>>
    {
        private readonly Rezervise.Application.Features.Capacity.PublicAvailability? _availability;
        private readonly ISender? _sender;
        private readonly IDateTimeService? _clock;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<City> _cityRepository;
        private readonly IRepository<BusinessCategory> _businessCategoryRepository;
        private readonly PublicUrlOptions _publicUrl;

        public SearchBusinessesQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<User> userRepository,
            IRepository<City> cityRepository,
            IRepository<BusinessCategory> businessCategoryRepository, ISender? sender = null, IDateTimeService? clock = null, Rezervise.Application.Features.Capacity.PublicAvailability? availability = null,
            PublicUrlOptions? publicUrl = null)
        {
            _availability = availability;
            _businessRepository = businessRepository;
            _sender = sender;
            _clock = clock;
            _userRepository = userRepository;
            _cityRepository = cityRepository;
            _businessCategoryRepository = businessCategoryRepository;
            _publicUrl = publicUrl ?? new PublicUrlOptions();
        }

        public async Task<Result<List<BusinessDto>>> Handle(SearchBusinessesQuery request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Temel filtre: aktif, ONAYLANMIŞ, silinmemiş.
                //    Görünürlüğün tek kapısı backoffice onayıdır; IsVerified ayrı
                //    bir doğrulama bayrağıdır ve aramayı engellememelidir.
                //    Onay bekleyen işletmeler backoffice onayına kadar listelenmez.
                Expression<Func<Business, bool>> predicate = b =>
                    b.IsActive &&
                    b.IsApproved &&
                    !b.IsDeleted;

                // 2. Kategori filtresi (opsiyonel)
                //    İstemci kök kategori gönderebilir; alt kategoriler ve kategori
                //    atanmamış eski kayıtlar işletme tipiyle de eşleştirilir.
                if (request.CategoryId.HasValue)
                {
                    var categoryId = request.CategoryId.Value;
                    var categories = await _businessCategoryRepository.FindAsync(
                        c => !c.IsDeleted, cancellationToken);

                    var (categoryIds, businessType) = BusinessCategoryResolver.Resolve(categoryId, categories);

                    if (categoryIds.Count == 0)
                        return Result<List<BusinessDto>>.Failure(
                            Error.NotFound("Kategori", categoryId.ToString()));

                    var resolvedIds = categoryIds;
                    if (businessType.HasValue)
                    {
                        var resolvedType = businessType.Value;
                        predicate = predicate.AndAlso(b =>
                            (b.CategoryId.HasValue && resolvedIds.Contains(b.CategoryId.Value)) ||
                            b.BusinessType == resolvedType);
                    }
                    else
                    {
                        predicate = predicate.AndAlso(b =>
                            b.CategoryId.HasValue && resolvedIds.Contains(b.CategoryId.Value));
                    }
                }

                // 3. Konum çözümleme: istekte gelen değer varsa o kullanılır ve ASLA ezilmez.
                //    İstekte konum gelmediyse kullanıcının kayıtlı adresi devreye girer.
                var cityId = request.CityId;
                var districtId = request.DistrictId;

                // İstekte şehir ADI geldiyse ID'ye çözülür. Address bir value object öldüğü ve
                // City navigasyonu içermediği için önce ID çözümü, sonra Address.CityId filtresi gerekir.
                // CityId doluysa ada hiç bakılmaz; sayısal ID her zaman öncelikli.
                if (!cityId.HasValue && !string.IsNullOrWhiteSpace(request.City))
                {
                    var rawCity = request.City.Trim();
                    var normalized = SearchNormalizer.Normalize(rawCity);
                    var lowered = rawCity.ToLower();

                    // 1) Tam eşleşme (normalize edilmiş arama adı veya birebir ad)
                    var citiesByName = await _cityRepository.FindAsync(
                        c => c.SearchName == normalized || c.Name.ToLower() == lowered,
                        cancellationToken);

                    var resolvedCity = citiesByName.FirstOrDefault();

                    // 2) Tam eşleşme yoksa kısmı eşleşmeye düş (orn. "Ankar" -> "Ankara")
                    if (resolvedCity is null)
                    {
                        var citiesByPartial = await _cityRepository.FindAsync(
                            c => c.SearchName.Contains(normalized) || c.Name.ToLower().Contains(lowered),
                            cancellationToken);

                        resolvedCity = citiesByPartial.FirstOrDefault();
                    }

                    if (resolvedCity is null)
                        return Result<List<BusinessDto>>.Failure(
                            Error.BusinessRule("Belirtilen şehir bulunamadı."));

                    cityId = resolvedCity.Id;
                }

                if (!cityId.HasValue && !districtId.HasValue && !request.Lat.HasValue && request.CurrentUserId.HasValue)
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

                if (!cityId.HasValue && !districtId.HasValue && !request.Lat.HasValue)
                    return Result<List<BusinessDto>>.Failure(
                        Error.BusinessRule("Arama için şehir veya ilçe bilgisi gereklidir."));

                if (cityId.HasValue)
                    predicate = predicate.AndAlso(b => b.Address.CityId == cityId.Value);

                // 4. İlçe filtresi (opsiyonel)
                if (districtId.HasValue)
                {
                    predicate = predicate.AndAlso(b => b.Address.DistrictId == districtId.Value);
                }

                // 5. Locality filtresi (opsiyonel)
                if (request.LocalityId.HasValue)
                {
                    predicate = predicate.AndAlso(b => b.Address.LocalityId == request.LocalityId.Value);
                }

                // 6. Mahalle filtresi (opsiyonel)
                if (request.NeighborhoodId.HasValue)
                {
                    predicate = predicate.AndAlso(b => b.Address.NeighborhoodId == request.NeighborhoodId.Value);
                }

                // 5. Verileri getir
                if (request.Lat.HasValue != request.Lng.HasValue || request.Lat is < -90 or > 90 || request.Lng is < -180 or > 180
                    || request.Radius <= 0 || request.Radius.HasValue && request.Lat == null || request.MinRating is <0 or >5
                    || request.MinPrice < 0 || request.MaxPrice < 0 || request.MaxPrice < request.MinPrice)
                    return Result<List<BusinessDto>>.Failure(Error.Validation("Konum, puan veya fiyat aralığı geçersiz."));
                if (request.MinRating.HasValue)
                    predicate = predicate.AndAlso(b => (b.Rating ?? 0) >= request.MinRating.Value);
                if (request.ServiceId != null || request.MinPrice != null || request.MaxPrice != null)
                    predicate = predicate.AndAlso(b => b.Services.Any(s => s.IsActive && !s.IsDeleted
                        && (request.ServiceId == null || s.Id == request.ServiceId)
                        && (request.MinPrice == null || s.PriceAmount >= request.MinPrice)
                        && (request.MaxPrice == null || s.PriceAmount <= request.MaxPrice)));
                var businesses = await _businessRepository.FindAsync(predicate, cancellationToken);
                var origin = request.Lat == null ? null : new Domain.ValueObjects.Coordinates(request.Lat,request.Lng);
                double? Distance(Business b) => origin != null && b.Address?.Coordinates is {} point ? origin.DistanceTo(point) : null;
                if (request.Radius.HasValue)
                    businesses = businesses.Where(b => Distance(b) <= request.Radius).ToList();
                var next = new Dictionary<Guid,DateTime?>();
                if (request.AvailableToday && _sender != null && _clock != null)
                {
                    var date = _clock.ToBusinessLocalTime(_clock.UtcNow).Date;
                    foreach (var b in businesses)
                    {
                        var details = await _businessRepository.GetByIdWithIncludesAsync(b.Id,cancellationToken,
                            x=>x.Services,x=>x.Employees);
                        if (details == null) continue;
                        if (_availability != null)
                        {
                            var candidate = await _availability.First(b.Id, details.Services.Where(s=>
                                (request.ServiceId==null||request.ServiceId==s.Id) &&
                                (request.MinPrice==null||s.PriceAmount>=request.MinPrice) &&
                                (request.MaxPrice==null||s.PriceAmount<=request.MaxPrice)),1,cancellationToken);
                            if (candidate != null) next[b.Id]=candidate;
                            continue;
                        }
                        foreach (var service in details.Services.Where(s=>s.IsActive&&!s.IsDeleted&&
                            (request.ServiceId==null||request.ServiceId==s.Id)&&
                            (request.MinPrice==null||s.PriceAmount>=request.MinPrice)&&
                            (request.MaxPrice==null||s.PriceAmount<=request.MaxPrice)))
                        foreach (var staff in details.Employees.Where(e=>e.IsActive&&!e.IsDeleted&&e.IsAvailableForBooking))
                        {
                            var result = await _sender.Send(new Appointments.Queries.GetAvailableSlots.GetAvailableSlotsQuery
                                { BusinessId=b.Id,ServiceId=service.Id,EmployeeId=staff.Id,Date=date },cancellationToken);
                            var slot = result.Value?.Where(x=>x.IsAvailable).Min(x=>(DateTime?)x.StartTime);
                            if (slot.HasValue && (!next.ContainsKey(b.Id)||next[b.Id]>slot)) next[b.Id]=slot;
                        }
                    }
                    businesses = businesses.Where(b=>next.ContainsKey(b.Id)).ToList();
                }

                // 6. Sıralama ve sayfalama
                var pagedBusinesses = businesses
                    .OrderByDescending(b => b.IsFeatured && (b.FeaturedUntil == null || b.FeaturedUntil > (_clock?.UtcNow ?? DateTime.UtcNow)))
                    .ThenByDescending(b => b.Rating)
                    .ThenBy(b => Distance(b) ?? double.MaxValue)
                    .ThenBy(b => next.GetValueOrDefault(b.Id))
                    .ThenBy(b => b.Name)
                    .Skip((request.PageNumber - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .ToList();

                // 7. DTO'ya dönüştür
                var dtos = pagedBusinesses.Select(b => new BusinessDto
                {
                    Id = b.Id,
                    NextAvailableAt = next.GetValueOrDefault(b.Id),
                    DistanceKm = Distance(b),
                    AppointmentPolicy = b.AppointmentPolicy,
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