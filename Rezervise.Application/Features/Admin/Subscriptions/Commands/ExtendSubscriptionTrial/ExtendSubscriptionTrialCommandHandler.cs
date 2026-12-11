using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Commands.ExtendSubscriptionTrial
{
    /// <summary>
    /// Trial süresini yalnızca yönetici uzatır. Her uzatma
    /// <see cref="SubscriptionTrialExtension"/> ve <c>AdminAuditLog</c>
    /// kaydı üretir; gerekçe zorunludur.
    /// </summary>
    public class ExtendSubscriptionTrialCommand
        : IRequest<Result<TrialExtensionResultDto>>
    {
        public Guid SubscriptionId { get; set; }
        public int Days { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public class ExtendSubscriptionTrialCommandHandler
        : IRequestHandler<ExtendSubscriptionTrialCommand, Result<TrialExtensionResultDto>>
    {
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<SubscriptionTrialExtension> _extensionRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;
        private readonly IDateTimeService _dateTime;

        public ExtendSubscriptionTrialCommandHandler(
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionTrialExtension> extensionRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext,
            IDateTimeService dateTime)
        {
            _subscriptionRepository = subscriptionRepository;
            _extensionRepository = extensionRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
            _dateTime = dateTime;
        }

        public async Task<Result<TrialExtensionResultDto>> Handle(
            ExtendSubscriptionTrialCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (request.Days <= 0 || request.Days > 365)
                    return Result<TrialExtensionResultDto>.Failure(
                        Error.Validation("Uzatma gün sayısı 1-365 arasında olmalıdır."));

                if (string.IsNullOrWhiteSpace(request.Reason))
                    return Result<TrialExtensionResultDto>.Failure(
                        SubscriptionErrors.TrialExtensionRequiresReason());

                if (_currentUser.UserId is null)
                    return Result<TrialExtensionResultDto>.Failure(
                        Error.Unauthorized("Trial uzatma için yönetici kimliği gerekli."));

                var subscription = await _subscriptionRepository.GetByIdAsync(
                    request.SubscriptionId, cancellationToken);

                if (subscription is null)
                    return Result<TrialExtensionResultDto>.Failure(SubscriptionErrors.SubscriptionNotFound());

                if (subscription.Status != EnumSubscriptionStatus.Trial)
                    return Result<TrialExtensionResultDto>.Failure(
                        Error.BusinessRule("Trial yalnızca deneme dönemindeki abonelikte uzatılabilir."));

                var now = _dateTime.UtcNow;
                var previousEnd = subscription.TrialEndsAt ?? now;
                var newEnd = previousEnd.AddDays(request.Days);

                subscription.ExtendTrial(newEnd);

                var extension = new SubscriptionTrialExtension(
                    subscription.Id,
                    subscription.BusinessId,
                    previousEnd,
                    newEnd,
                    request.Days,
                    request.Reason,
                    _currentUser.UserId.Value);

                await _extensionRepository.AddAsync(extension, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink,
                    _auditContext,
                    _currentUser.UserId,
                    subscription.BusinessId,
                    "BusinessSubscription",
                    subscription.Id.ToString(),
                    "TrialExtended",
                    $"TrialEndsAt={previousEnd:O}",
                    $"TrialEndsAt={newEnd:O}; Days={request.Days}",
                    request.Reason,
                    cancellationToken);

                return Result<TrialExtensionResultDto>.Success(new TrialExtensionResultDto
                {
                    SubscriptionId = subscription.Id,
                    PreviousTrialEndsAt = previousEnd,
                    NewTrialEndsAt = newEnd,
                    ExtendedDays = request.Days
                });
            }
            catch (DomainException ex)
            {
                return Result<TrialExtensionResultDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<TrialExtensionResultDto>.Failure(
                    Error.Internal("Trial uzatılırken bir hata oluştu.", ex.Message));
            }
        }
    }
}
