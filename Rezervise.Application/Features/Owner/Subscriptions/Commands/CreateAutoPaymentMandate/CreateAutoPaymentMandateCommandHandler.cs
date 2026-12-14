using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Owner.Subscriptions.Commands.CreateAutoPaymentMandate
{
    /// <summary>
    /// Otomatik ödeme talimatı oluşturur. Sağlayıcı merchant bilgileri
    /// yoksa talimat yerelde <c>PendingProviderSetup</c> durumunda saklanır;
    /// sağlayıcı bağlandığında etkinleştirilebilir.
    /// </summary>
    public class CreateAutoPaymentMandateCommand
        : IRequest<Result<AutoPaymentMandateDto>>
    {
        public Guid BusinessId { get; set; }
        public Guid? SubscriptionId { get; set; }
    }

    public class CreateAutoPaymentMandateCommandHandler
        : IRequestHandler<CreateAutoPaymentMandateCommand, Result<AutoPaymentMandateDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<AutoPaymentMandate> _mandateRepository;
        private readonly IPaymentProvider _paymentProvider;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;

        public CreateAutoPaymentMandateCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<AutoPaymentMandate> mandateRepository,
            IPaymentProvider paymentProvider,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork)
        {
            _businessRepository = businessRepository;
            _subscriptionRepository = subscriptionRepository;
            _mandateRepository = mandateRepository;
            _paymentProvider = paymentProvider;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<AutoPaymentMandateDto>> Handle(
            CreateAutoPaymentMandateCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<AutoPaymentMandateDto>.Failure(owned.Error!);

                Guid? subscriptionId = request.SubscriptionId;

                if (subscriptionId is null)
                {
                    var subscriptions = await _subscriptionRepository.FindAsync(
                        s => s.BusinessId == request.BusinessId && !s.IsDeleted,
                        cancellationToken);

                    subscriptionId = subscriptions
                        .Where(s => s.IsActiveAt(DateTime.UtcNow))
                        .OrderByDescending(s => s.StartAt)
                        .FirstOrDefault()?.Id
                        ?? subscriptions
                            .OrderByDescending(s => s.StartAt)
                            .FirstOrDefault()?.Id;
                }

                var existing = await _mandateRepository.FindAsync(
                    m => m.BusinessId == request.BusinessId
                        && m.Status != EnumMandateStatus.Cancelled
                        && !m.IsDeleted,
                    cancellationToken);

                if (existing.Count > 0)
                {
                    return Result<AutoPaymentMandateDto>.Failure(
                        Error.Conflict("Bu işletme için aktif bir otomatik ödeme talimatı zaten var."));
                }

                var status = _paymentProvider.IsConfigured
                    ? EnumMandateStatus.Active
                    : EnumMandateStatus.PendingProviderSetup;

                var mandate = new AutoPaymentMandate(
                    request.BusinessId,
                    subscriptionId,
                    _paymentProvider.Name,
                    status,
                    _currentUser.UserId!.Value);

                await _mandateRepository.AddAsync(mandate, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<AutoPaymentMandateDto>.Success(SubscriptionMapping.ToMandate(mandate));
            }
            catch (DomainException ex)
            {
                return Result<AutoPaymentMandateDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<AutoPaymentMandateDto>.Failure(
                    Error.Internal("Ödeme talimatı oluşturulurken bir hata oluştu.", ex.Message));
            }
        }
    }
}
