using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Commands.UpdateSubscriptionPlanByAdmin
{
    /// <summary>
    /// Backoffice ucu: paket adı, personel kapasitesi ve aylık/yıllık
    /// fiyatları günceller. Fiyat geçmişi silinmez; yeni tutar yeni fiyat
    /// satırı olarak eklenir, eski açık satır kapatılır.
    /// </summary>
    public class UpdateSubscriptionPlanByAdminCommand : IRequest<Result<Guid>>
    {
        public Guid PlanId { get; set; }
        public string? Name { get; set; }
        public int? MaxEmployeeCount { get; set; }
        public bool? IsActive { get; set; }

        /// <summary>Aylık fiyat (KDV hariç). Boşsa aylık fiyat değişmez.</summary>
        public decimal? MonthlyNetAmount { get; set; }

        /// <summary>Yıllık fiyat (KDV hariç). Boşsa yıllık fiyat değişmez.</summary>
        public decimal? YearlyNetAmount { get; set; }

        public decimal VatRate { get; set; } = 20m;
        public string? Reason { get; set; }
    }

    public class UpdateSubscriptionPlanByAdminCommandHandler
        : IRequestHandler<UpdateSubscriptionPlanByAdminCommand, Result<Guid>>
    {
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<SubscriptionPlanPrice> _priceRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;
        private readonly IDateTimeService _dateTime;

        public UpdateSubscriptionPlanByAdminCommandHandler(
            IRepository<SubscriptionPlan> planRepository,
            IRepository<SubscriptionPlanPrice> priceRepository,
            ISubscriptionPricingService pricing,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext,
            IDateTimeService dateTime)
        {
            _planRepository = planRepository;
            _priceRepository = priceRepository;
            _pricing = pricing;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
            _dateTime = dateTime;
        }

        public async Task<Result<Guid>> Handle(
            UpdateSubscriptionPlanByAdminCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var plan = await _planRepository.GetByIdAsync(request.PlanId, cancellationToken);

                if (plan is null || plan.IsDeleted)
                    return Result<Guid>.Failure(Error.NotFound("Plan", request.PlanId.ToString()));

                var oldValues = $"Name={plan.Name}; MaxEmployees={plan.MaxEmployeeCount}; "
                    + $"IsActive={plan.IsActive}";

                if (!string.IsNullOrWhiteSpace(request.Name))
                    plan.SetName(request.Name.Trim());

                if (request.MaxEmployeeCount.HasValue)
                    plan.SetMaxEmployeeCount(request.MaxEmployeeCount.Value);

                if (request.IsActive.HasValue)
                {
                    if (request.IsActive.Value)
                        plan.Activate();
                    else
                        plan.Deactivate();
                }

                var now = _dateTime.UtcNow;

                if (request.MonthlyNetAmount.HasValue)
                {
                    await ReplacePriceAsync(
                        plan,
                        EnumBillingPeriod.Monthly,
                        request.MonthlyNetAmount.Value,
                        request.VatRate,
                        now,
                        cancellationToken);
                }

                if (request.YearlyNetAmount.HasValue)
                {
                    await ReplacePriceAsync(
                        plan,
                        EnumBillingPeriod.Yearly,
                        request.YearlyNetAmount.Value,
                        request.VatRate,
                        now,
                        cancellationToken);
                }

                await _planRepository.UpdateAsync(plan, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink,
                    _auditContext,
                    _currentUser.UserId,
                    businessId: null,
                    entityType: "SubscriptionPlan",
                    entityId: plan.Id.ToString(),
                    action: "UpdatePlan",
                    oldValues: oldValues,
                    newValues: $"Name={plan.Name}; MaxEmployees={plan.MaxEmployeeCount}; "
                        + $"IsActive={plan.IsActive}; MonthlyNet={request.MonthlyNetAmount}; "
                        + $"YearlyNet={request.YearlyNetAmount}; Vat={request.VatRate}",
                    reason: request.Reason,
                    cancellationToken: cancellationToken);

                return Result<Guid>.Success(plan.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(
                    Error.Internal("Admin paket güncelleme sırasında bir hata oluştu.", ex.Message));
            }
        }

        /// <summary>
        /// Dönem için geçerli açık fiyat satırını kapatır ve yeni tutarı
        /// yeni satır olarak ekler. Aynı saniyedeki tekrar güncellemede
        /// mevcut satır güncellenir.
        /// </summary>
        private async Task ReplacePriceAsync(
            SubscriptionPlan plan,
            EnumBillingPeriod period,
            decimal netAmount,
            decimal vatRate,
            DateTime now,
            CancellationToken cancellationToken)
        {
            if (netAmount <= 0)
                throw new DomainException("Paket fiyatı sıfırdan büyük olmalıdır.");

            var prices = await _priceRepository.FindAsync(
                p => p.PlanId == plan.Id && p.BillingPeriod == period && !p.IsDeleted,
                cancellationToken);

            var latest = prices
                .OrderByDescending(p => p.ValidFrom)
                .FirstOrDefault();

            var breakdown = _pricing.CalculateFromNet(netAmount, vatRate, plan.Currency);

            if (latest is not null
                && latest.IsActive
                && latest.ValidFrom == now
                && latest.ValidTo is null)
            {
                latest.SetAmounts(breakdown.NetAmount, breakdown.VatRate);
                await _priceRepository.UpdateAsync(latest, cancellationToken);
                return;
            }

            if (latest is not null
                && latest.IsActive
                && latest.ValidFrom < now
                && (latest.ValidTo is null || latest.ValidTo > now))
            {
                latest.SetValidity(latest.ValidFrom, now);
                await _priceRepository.UpdateAsync(latest, cancellationToken);
            }

            await _pricing.EnsureNoOverlapAsync(
                plan.Id,
                period,
                now,
                validTo: null,
                excludePriceId: null,
                cancellationToken);

            var price = new SubscriptionPlanPrice(
                plan.Id,
                period,
                breakdown.NetAmount,
                breakdown.VatRate,
                now,
                validTo: null,
                currency: breakdown.Currency);

            await _priceRepository.AddAsync(price, cancellationToken);
        }
    }
}
