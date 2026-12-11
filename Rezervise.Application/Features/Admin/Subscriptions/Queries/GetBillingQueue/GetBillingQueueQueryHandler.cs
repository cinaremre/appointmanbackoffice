using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Queries.GetBillingQueue
{
    /// <summary>
    /// Ödemesi alınmış (Paid) ve faturası kesilecek abonelik ödemeleri.
    /// Varsayılan olarak Pending/Queued fatura durumları listelenir.
    /// </summary>
    public class GetBillingQueueQuery : IRequest<Result<AdminPagedResult<BillingQueueItemDto>>>
    {
        public bool IncludeInvoiced { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class GetBillingQueueQueryHandler
        : IRequestHandler<GetBillingQueueQuery, Result<AdminPagedResult<BillingQueueItemDto>>>
    {
        private readonly IRepository<SubscriptionPayment> _paymentRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<Business> _businessRepository;

        public GetBillingQueueQueryHandler(
            IRepository<SubscriptionPayment> paymentRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionPlan> planRepository,
            IRepository<Business> businessRepository)
        {
            _paymentRepository = paymentRepository;
            _subscriptionRepository = subscriptionRepository;
            _planRepository = planRepository;
            _businessRepository = businessRepository;
        }

        public async Task<Result<AdminPagedResult<BillingQueueItemDto>>> Handle(
            GetBillingQueueQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var page = AdminPaging.NormalizePage(request.Page);
                var pageSize = AdminPaging.ClampPageSize(request.PageSize);

                var payments = await _paymentRepository.FindAsync(
                    p => !p.IsDeleted
                        && !p.IsRefund
                        && p.Status == EnumSubscriptionPaymentStatus.Paid
                        && (p.InvoiceStatus == EnumInvoiceStatus.Pending
                            || p.InvoiceStatus == EnumInvoiceStatus.Queued
                            || (request.IncludeInvoiced && p.InvoiceStatus == EnumInvoiceStatus.Invoiced)),
                    cancellationToken);

                var ordered = payments
                    .OrderByDescending(p => p.PaidAt ?? p.CreatedAt)
                    .ThenBy(p => p.Id)
                    .ToList();

                var pageItems = ordered
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                var subscriptionIds = pageItems.Select(p => p.SubscriptionId).Distinct().ToArray();
                var businessIds = pageItems.Select(p => p.BusinessId).Distinct().ToArray();

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => subscriptionIds.Contains(s.Id), cancellationToken);

                var subscriptionById = subscriptions.ToDictionary(s => s.Id);

                var planIds = subscriptions.Select(s => s.PlanId).Distinct().ToArray();

                var plans = await _planRepository.FindAsync(
                    p => planIds.Contains(p.Id), cancellationToken);

                var planById = plans.ToDictionary(p => p.Id);

                var businesses = await _businessRepository.FindAsync(
                    b => businessIds.Contains(b.Id), cancellationToken);

                var businessById = businesses.ToDictionary(b => b.Id);

                var items = pageItems.Select(payment =>
                {
                    subscriptionById.TryGetValue(payment.SubscriptionId, out var subscription);
                    planById.TryGetValue(subscription?.PlanId ?? Guid.Empty, out var plan);
                    businessById.TryGetValue(payment.BusinessId, out var business);

                    return new BillingQueueItemDto
                    {
                        PaymentId = payment.Id,
                        BusinessId = payment.BusinessId,
                        BusinessName = business?.Name ?? string.Empty,
                        SubscriptionId = payment.SubscriptionId,
                        PlanName = plan?.Name ?? string.Empty,
                        NetAmount = payment.NetAmount,
                        VatAmount = payment.VatAmount,
                        GrossAmount = payment.GrossAmount,
                        Currency = payment.Currency,
                        PeriodStart = payment.PeriodStart,
                        PeriodEnd = payment.PeriodEnd,
                        PaidAt = payment.PaidAt,
                        InvoiceStatus = payment.InvoiceStatus,
                        InvoiceNumber = payment.InvoiceNumber
                    };
                }).ToList();

                return Result<AdminPagedResult<BillingQueueItemDto>>.Success(
                    new AdminPagedResult<BillingQueueItemDto>
                    {
                        Items = items,
                        Page = page,
                        PageSize = pageSize,
                        TotalCount = ordered.Count
                    });
            }
            catch (Exception ex)
            {
                return Result<AdminPagedResult<BillingQueueItemDto>>.Failure(
                    Error.Internal("Faturalandırma kuyruğu getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
