using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Owner.Subscriptions.Queries.GetAutoPaymentMandates
{
    /// <summary>İşletme sahibinin otomatik ödeme talimatları.</summary>
    public class GetAutoPaymentMandatesQuery
        : IRequest<Result<IReadOnlyList<AutoPaymentMandateDto>>>
    {
        public Guid BusinessId { get; set; }
    }

    public class GetAutoPaymentMandatesQueryHandler
        : IRequestHandler<GetAutoPaymentMandatesQuery, Result<IReadOnlyList<AutoPaymentMandateDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<AutoPaymentMandate> _mandateRepository;
        private readonly ICurrentUserService _currentUser;

        public GetAutoPaymentMandatesQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<AutoPaymentMandate> mandateRepository,
            ICurrentUserService currentUser)
        {
            _businessRepository = businessRepository;
            _mandateRepository = mandateRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<IReadOnlyList<AutoPaymentMandateDto>>> Handle(
            GetAutoPaymentMandatesQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<IReadOnlyList<AutoPaymentMandateDto>>.Failure(owned.Error!);

                var mandates = await _mandateRepository.FindAsync(
                    m => m.BusinessId == request.BusinessId && !m.IsDeleted,
                    cancellationToken);

                var result = mandates
                    .OrderByDescending(m => m.CreatedAt)
                    .Select(SubscriptionMapping.ToMandate)
                    .ToList();

                return Result<IReadOnlyList<AutoPaymentMandateDto>>.Success(result);
            }
            catch (Exception ex)
            {
                return Result<IReadOnlyList<AutoPaymentMandateDto>>.Failure(
                    Error.Internal("Ödeme talimatları getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
