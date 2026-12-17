using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Subscriptions.Queries.GetMySubscriptionPayments
{
    /// <summary>İşletme sahibinin abonelik ödeme/iade geçmişi.</summary>
    public class GetMySubscriptionPaymentsQuery
        : IRequest<Result<AdminPagedResult<SubscriptionPaymentDto>>>
    {
        public Guid BusinessId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class GetMySubscriptionPaymentsQueryHandler
        : IRequestHandler<GetMySubscriptionPaymentsQuery, Result<AdminPagedResult<SubscriptionPaymentDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<SubscriptionPayment> _paymentRepository;
        private readonly ICurrentUserService _currentUser;
        private readonly IRepository<SubscriptionPaymentLine>? _paymentLineRepository;

        public GetMySubscriptionPaymentsQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<SubscriptionPayment> paymentRepository,
            ICurrentUserService currentUser,
            IRepository<SubscriptionPaymentLine>? paymentLineRepository = null)
        {
            _businessRepository = businessRepository;
            _paymentRepository = paymentRepository;
            _currentUser = currentUser;
            _paymentLineRepository = paymentLineRepository;
        }

        public async Task<Result<AdminPagedResult<SubscriptionPaymentDto>>> Handle(
            GetMySubscriptionPaymentsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<AdminPagedResult<SubscriptionPaymentDto>>.Failure(owned.Error!);

                var page = AdminPaging.NormalizePage(request.Page);
                var pageSize = AdminPaging.ClampPageSize(request.PageSize);

                var businessId = request.BusinessId;
                var fromDate = request.FromDate;
                var toDate = request.ToDate;

                var payments = await _paymentRepository.FindAsync(
                    p => p.BusinessId == businessId
                        && !p.IsDeleted
                        && (fromDate == null || (p.PaidAt != null && p.PaidAt >= fromDate))
                        && (toDate == null || (p.PaidAt != null && p.PaidAt <= toDate)),
                    cancellationToken);

                var ordered = payments
                    .OrderByDescending(p => p.PaidAt ?? p.CreatedAt)
                    .ThenBy(p => p.Id)
                    .ToList();

                var pageItems = ordered
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                var linesByPayment = new Dictionary<Guid, List<SubscriptionPaymentLine>>();

                if (_paymentLineRepository is not null && pageItems.Count > 0)
                {
                    var paymentIds = pageItems.Select(p => p.Id).ToHashSet();
                    var allLines = await _paymentLineRepository.FindAsync(
                        l => paymentIds.Contains(l.PaymentId) && !l.IsDeleted,
                        cancellationToken);

                    linesByPayment = allLines
                        .GroupBy(l => l.PaymentId)
                        .ToDictionary(g => g.Key, g => g.OrderBy(l => l.CreatedAt).ToList());
                }

                var items = pageItems
                    .Select(p => SubscriptionMapping.ToPayment(
                        p,
                        linesByPayment.TryGetValue(p.Id, out var lines) ? lines : null))
                    .ToList();

                return Result<AdminPagedResult<SubscriptionPaymentDto>>.Success(
                    new AdminPagedResult<SubscriptionPaymentDto>
                    {
                        Items = items,
                        Page = page,
                        PageSize = pageSize,
                        TotalCount = ordered.Count
                    });
            }
            catch (Exception ex)
            {
                return Result<AdminPagedResult<SubscriptionPaymentDto>>.Failure(
                    Error.Internal("Ödeme geçmişi getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
