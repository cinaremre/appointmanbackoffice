using System.Text.Json;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Features.Commands.ManageFeaturePrices
{
    /// <summary>
    /// Admin: özelliğe yeni fiyat satırı ekler. Geçmiş silinmez; önceki
    /// geçerli fiyatın bitişi yeni fiyatın başlangıcına çekilir.
    /// </summary>
    public class AddFeaturePriceByAdminCommand : IRequest<Result<Guid>>
    {
        public Guid FeatureId { get; set; }
        public EnumBillingPeriod BillingPeriod { get; set; } = EnumBillingPeriod.Monthly;
        public decimal NetAmount { get; set; }
        public decimal VatRate { get; set; } = 20m;
        public string Currency { get; set; } = "TRY";
        public DateTime? ValidFrom { get; set; }
    }

    public class AddFeaturePriceByAdminCommandHandler
        : IRequestHandler<AddFeaturePriceByAdminCommand, Result<Guid>>
    {
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<FeaturePrice> _priceRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeService _dateTime;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public AddFeaturePriceByAdminCommandHandler(
            IRepository<FeatureDefinition> featureRepository,
            IRepository<FeaturePrice> priceRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IDateTimeService dateTime,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _featureRepository = featureRepository;
            _priceRepository = priceRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _dateTime = dateTime;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<Guid>> Handle(
            AddFeaturePriceByAdminCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var feature = await _featureRepository.GetByIdAsync(request.FeatureId, cancellationToken);

                if (feature is null || feature.IsDeleted)
                    return Result<Guid>.Failure(Error.NotFound("Özellik", request.FeatureId.ToString()));

                if(feature.Kind != FeatureKind.AddOn || !Enum.IsDefined(request.BillingPeriod))
                    return Result<Guid>.Failure(Error.Validation("Yalnızca geçerli eklenti dönemleri fiyatlandırılabilir."));
                var validFrom = DateTime.SpecifyKind(
                    request.ValidFrom ?? _dateTime.UtcNow, DateTimeKind.Utc);

                var prices = await _priceRepository.FindAsync(
                    p => p.FeatureId == request.FeatureId
                        && p.BillingPeriod == request.BillingPeriod
                        && !p.IsDeleted,
                    cancellationToken);

                if (prices.Any(p => p.ValidFrom == validFrom))
                    return Result<Guid>.Failure(Error.Conflict(
                        "Bu tarihte aynı dönem için fiyat zaten tanımlı."));

                var price = new FeaturePrice(
                    request.FeatureId,
                    request.BillingPeriod,
                    request.NetAmount,
                    request.VatRate,
                    validFrom,
                    prices.Where(p=>p.ValidFrom>validFrom).Min(p=>(DateTime?)p.ValidFrom),
                    request.Currency);

                foreach (var previous in prices.Where(p => p.ValidFrom < validFrom && (p.ValidTo is null || p.ValidTo > validFrom)))
                {
                    previous.SetValidity(previous.ValidFrom, validFrom);
                    await _priceRepository.UpdateAsync(previous, cancellationToken);
                }

                await _priceRepository.AddAsync(price, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink, _auditContext, _currentUser.UserId, null,
                    "FeaturePrice", price.Id.ToString(), "Create",
                    null,
                    JsonSerializer.Serialize(new
                    {
                        price.FeatureId,
                        price.BillingPeriod,
                        price.NetAmount,
                        price.VatRate,
                        price.GrossAmount,
                        price.ValidFrom
                    }),
                    null, cancellationToken);

                return Result<Guid>.Success(price.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Fiyat kaydedilemedi.", ex.Message));
            }
        }
    }

    /// <summary>Admin: mevcut fiyat satırını günceller (geçmiş satır silinmez).</summary>
    public class UpdateFeaturePriceByAdminCommand : IRequest<Result<bool>>
    {
        public Guid FeatureId { get; set; }
        public Guid PriceId { get; set; }
        public decimal NetAmount { get; set; }
        public decimal VatRate { get; set; } = 20m;
        public string Currency { get; set; } = "TRY";
        public DateTime? ValidFrom { get; set; }
        public DateTime? ValidTo { get; set; }
    }

    public class UpdateFeaturePriceByAdminCommandHandler
        : IRequestHandler<UpdateFeaturePriceByAdminCommand, Result<bool>>
    {
        private readonly IRepository<FeaturePrice> _priceRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public UpdateFeaturePriceByAdminCommandHandler(
            IRepository<FeaturePrice> priceRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _priceRepository = priceRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<bool>> Handle(
            UpdateFeaturePriceByAdminCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var price = await _priceRepository.GetByIdAsync(request.PriceId, cancellationToken);

                if (price is null || price.IsDeleted || price.FeatureId != request.FeatureId)
                    return Result<bool>.Failure(Error.NotFound("Fiyat", request.PriceId.ToString()));

                var oldValues = JsonSerializer.Serialize(new
                {
                    price.NetAmount,
                    price.VatRate,
                    price.ValidFrom,
                    price.ValidTo
                });

                var start = request.ValidFrom ?? DateTime.UtcNow;
                if (start <= price.ValidFrom || start >= price.ValidTo || request.ValidTo > price.ValidTo)
                    return Result<bool>.Failure(Error.Validation("Yeni fiyat başlangıcı seçilen fiyat dönemi içinde olmalıdır."));
                var replacement = new FeaturePrice(price.FeatureId,price.BillingPeriod,request.NetAmount,
                    request.VatRate,start,request.ValidTo ?? price.ValidTo,request.Currency);
                price.SetValidity(price.ValidFrom,start);
                await _priceRepository.UpdateAsync(price,cancellationToken);
                await _priceRepository.AddAsync(replacement,cancellationToken);
                price = replacement;
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink, _auditContext, _currentUser.UserId, null,
                    "FeaturePrice", price.Id.ToString(), "Update",
                    oldValues,
                    JsonSerializer.Serialize(new
                    {
                        price.NetAmount,
                        price.VatRate,
                        price.ValidFrom,
                        price.ValidTo
                    }),
                    null, cancellationToken);

                return Result<bool>.Success(true);
            }
            catch (DomainException ex)
            {
                return Result<bool>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<bool>.Failure(Error.Internal("Fiyat güncellenemedi.", ex.Message));
            }
        }
    }

    /// <summary>Admin: özellik fiyat geçmişini döndürür.</summary>
    public class GetFeaturePriceHistoryQuery : IRequest<Result<IReadOnlyList<FeaturePriceAdminDto>>>
    {
        public Guid FeatureId { get; set; }
    }

    public class FeaturePriceAdminDto
    {
        public Guid Id { get; init; }
        public Guid FeatureId { get; init; }
        public EnumBillingPeriod BillingPeriod { get; init; }
        public decimal NetAmount { get; init; }
        public decimal VatRate { get; init; }
        public decimal GrossAmount { get; init; }
        public string Currency { get; init; } = string.Empty;
        public DateTime ValidFrom { get; init; }
        public DateTime? ValidTo { get; init; }
        public bool IsActive { get; init; }
    }

    public class GetFeaturePriceHistoryQueryHandler
        : IRequestHandler<GetFeaturePriceHistoryQuery, Result<IReadOnlyList<FeaturePriceAdminDto>>>
    {
        private readonly IRepository<FeaturePrice> _priceRepository;

        public GetFeaturePriceHistoryQueryHandler(IRepository<FeaturePrice> priceRepository)
        {
            _priceRepository = priceRepository;
        }

        public async Task<Result<IReadOnlyList<FeaturePriceAdminDto>>> Handle(
            GetFeaturePriceHistoryQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var prices = await _priceRepository.FindAsync(
                    p => p.FeatureId == request.FeatureId && !p.IsDeleted,
                    cancellationToken);

                var items = prices
                    .OrderBy(p => p.BillingPeriod)
                    .ThenByDescending(p => p.ValidFrom)
                    .Select(p => new FeaturePriceAdminDto
                    {
                        Id = p.Id,
                        FeatureId = p.FeatureId,
                        BillingPeriod = p.BillingPeriod,
                        NetAmount = p.NetAmount,
                        VatRate = p.VatRate,
                        GrossAmount = p.GrossAmount,
                        Currency = p.Currency,
                        ValidFrom = p.ValidFrom,
                        ValidTo = p.ValidTo,
                        IsActive = p.IsActive
                    })
                    .ToList();

                return Result<IReadOnlyList<FeaturePriceAdminDto>>.Success(items);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<FeaturePriceAdminDto>>.Failure(
                    Error.Internal("Fiyat geçmişi getirilemedi.", ex.Message));
            }
        }
    }
}
