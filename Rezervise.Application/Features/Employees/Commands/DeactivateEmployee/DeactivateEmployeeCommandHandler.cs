using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.DeactivateEmployee
{
    /// <summary>
    /// Personeli pasifleştirir. Ayrılan personel yeniden aktifleştirilemez;
    /// yeniden işe alımda yeni personel kaydı açılır. Pasifleştirme sonrası
    /// aktif personel sayısı paket kapasitesinin altına düşerse işletme
    /// sahibine uygun alt paket önerisi döndürülür.
    /// </summary>
    public class DeactivateEmployeeCommandHandler
        : IRequestHandler<DeactivateEmployeeCommand, Result<EmployeeDeactivationResultDto>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly ISubscriptionPricingService? _pricing;
        private readonly IRepository<SubscriptionPlan>? _planRepository;
        private readonly IDateTimeService? _dateTime;

        public DeactivateEmployeeCommandHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            ISubscriptionPricingService? pricing = null,
            IRepository<SubscriptionPlan>? planRepository = null,
            IDateTimeService? dateTime = null)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _pricing = pricing;
            _planRepository = planRepository;
            _dateTime = dateTime;
        }

        public async Task<Result<EmployeeDeactivationResultDto>> Handle(
            DeactivateEmployeeCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                // 1. İşletme kontrolü
                var business = await _businessRepository.GetByIdAsync(request.BusinessId, cancellationToken);
                if (business is null)
                {
                    return Result<EmployeeDeactivationResultDto>.Failure(
                        Error.NotFound("İşletme", request.BusinessId.ToString()));
                }

                // 2. Yetki kontrolü: gövde OwnerId'si değil, JWT kimliği esas alınır.
                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                {
                    return Result<EmployeeDeactivationResultDto>.Failure(
                        Error.Unauthorized("Bu çalışanı pasif etme yetkiniz yok."));
                }

                // 3. Çalışan kontrolü
                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null)
                {
                    return Result<EmployeeDeactivationResultDto>.Failure(
                        Error.NotFound("Çalışan", request.EmployeeId.ToString()));
                }

                // 4. Çalışan işletmeye ait mi?
                if (employee.BusinessId != request.BusinessId)
                {
                    return Result<EmployeeDeactivationResultDto>.Failure(
                        Error.BusinessRule("Çalışan bu işletmeye ait değil."));
                }

                // 5. Pasif et
                employee.Deactivate(request.Reason);

                // 6. Kaydet
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // 7. Limit ve alt paket önerisi: pasifleştirme sonrası aktif
                //    personel sayısı paket kapasitesinin altına düştüyse,
                //    aktif sayıyı karşılayan en yakın alt paket önerilir.
                var now = _dateTime?.UtcNow ?? DateTime.UtcNow;
                var limit = _pricing is null
                    ? null
                    : await _pricing.GetEmployeeLimitAsync(request.BusinessId, now, cancellationToken);

                var activeCount = limit?.ActiveEmployeeCount
                    ?? (await _employeeRepository.FindAsync(
                        e => e.BusinessId == request.BusinessId && e.IsActive && !e.IsDeleted,
                        cancellationToken)).Count;

                SubscriptionPlanSuggestionDto? suggestedPlan = null;
                var downgradeSuggested = false;
                string? message = null;

                if (limit is not null
                    && _pricing is not null
                    && _planRepository is not null
                    && activeCount < limit.MaxEmployeeCount)
                {
                    var candidates = await _planRepository.FindAsync(
                        p => p.IsActive
                            && !p.IsDeleted
                            && p.MaxEmployeeCount < limit.MaxEmployeeCount
                            && p.MaxEmployeeCount >= activeCount,
                        cancellationToken);

                    // Aktif personel sayısını karşılayan en yüksek kapasiteli
                    // (mevcut pakete en yakın) alt paket seçilir.
                    var candidate = candidates
                        .OrderByDescending(p => p.MaxEmployeeCount)
                        .FirstOrDefault();

                    if (candidate is not null)
                    {
                        var monthly = await _pricing.ResolveCurrentPriceAsync(
                            candidate.Id, EnumBillingPeriod.Monthly, now, cancellationToken);
                        var yearly = await _pricing.ResolveCurrentPriceAsync(
                            candidate.Id, EnumBillingPeriod.Yearly, now, cancellationToken);

                        suggestedPlan = new SubscriptionPlanSuggestionDto
                        {
                            PlanId = candidate.Id,
                            PlanName = candidate.Name,
                            MaxEmployeeCount = candidate.MaxEmployeeCount,
                            MonthlyGrossAmount = monthly?.GrossAmount,
                            YearlyGrossAmount = yearly?.GrossAmount,
                            Currency = monthly?.Currency ?? yearly?.Currency ?? candidate.Currency
                        };

                        downgradeSuggested = true;
                        message = $"Aktif personel sayınız {activeCount}. {candidate.Name} paketine "
                            + "geçerek abonelik maliyetinizi düşürebilirsiniz.";
                    }
                }

                return Result<EmployeeDeactivationResultDto>.Success(new EmployeeDeactivationResultDto
                {
                    EmployeeId = employee.Id,
                    ActiveEmployeeCount = activeCount,
                    PlanMaxEmployeeCount = limit?.MaxEmployeeCount,
                    DowngradeSuggested = downgradeSuggested,
                    Message = message,
                    SuggestedPlan = suggestedPlan
                });
            }
            catch (DomainException ex)
            {
                return Result<EmployeeDeactivationResultDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<EmployeeDeactivationResultDto>.Failure(
                    Error.Internal("Çalışan pasif edilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
