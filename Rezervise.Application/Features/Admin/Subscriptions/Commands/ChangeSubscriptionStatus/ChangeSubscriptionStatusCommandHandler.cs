using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Commands.ChangeSubscriptionStatus
{
    /// <summary>Yöneticinin abonelik durumu müdahaleleri.</summary>
    public enum AdminSubscriptionAction
    {
        Cancel = 0,
        Suspend = 1,
        Resume = 2
    }

    /// <summary>İptal/askıya alma/devam ettirme; her işlem denetim kaydı üretir.</summary>
    public class ChangeSubscriptionStatusCommand
        : IRequest<Result<SubscriptionSummaryDto>>
    {
        public Guid SubscriptionId { get; set; }
        public AdminSubscriptionAction Action { get; set; }
        public string? Reason { get; set; }
    }

    public class ChangeSubscriptionStatusCommandHandler
        : IRequestHandler<ChangeSubscriptionStatusCommand, Result<SubscriptionSummaryDto>>
    {
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly ISubscriptionPricingService _pricing;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;
        private readonly IDateTimeService _dateTime;

        public ChangeSubscriptionStatusCommandHandler(
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<SubscriptionPlan> planRepository,
            ISubscriptionPricingService pricing,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext,
            IDateTimeService dateTime)
        {
            _subscriptionRepository = subscriptionRepository;
            _planRepository = planRepository;
            _pricing = pricing;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
            _dateTime = dateTime;
        }

        public async Task<Result<SubscriptionSummaryDto>> Handle(
            ChangeSubscriptionStatusCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var subscription = await _subscriptionRepository.GetByIdAsync(
                    request.SubscriptionId, cancellationToken);

                if (subscription is null)
                    return Result<SubscriptionSummaryDto>.Failure(SubscriptionErrors.SubscriptionNotFound());

                var now = _dateTime.UtcNow;
                var oldStatus = subscription.Status;

                switch (request.Action)
                {
                    case AdminSubscriptionAction.Cancel:
                        var effectiveAt = subscription.CurrentPeriodEnd.HasValue
                                          && subscription.CurrentPeriodEnd.Value > now
                            ? subscription.CurrentPeriodEnd.Value
                            : _pricing.GetEndOfMonth(now);
                        subscription.Cancel(now, effectiveAt);
                        break;

                    case AdminSubscriptionAction.Suspend:
                        subscription.Suspend(now);
                        break;

                    case AdminSubscriptionAction.Resume:
                        subscription.Resume(now);
                        break;

                    default:
                        return Result<SubscriptionSummaryDto>.Failure(
                            Error.Validation("Geçersiz abonelik işlemi."));
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                var plan = await _planRepository.GetByIdAsync(subscription.PlanId, cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink,
                    _auditContext,
                    _currentUser.UserId,
                    subscription.BusinessId,
                    "BusinessSubscription",
                    subscription.Id.ToString(),
                    $"Status{request.Action}",
                    $"Status={oldStatus}",
                    $"Status={subscription.Status}; CancelEffectiveAt={subscription.CancelEffectiveAt:O}",
                    request.Reason,
                    cancellationToken);

                return Result<SubscriptionSummaryDto>.Success(
                    SubscriptionMapping.ToSummary(subscription, plan, now));
            }
            catch (DomainException ex)
            {
                return Result<SubscriptionSummaryDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<SubscriptionSummaryDto>.Failure(
                    Error.Internal("Abonelik durumu değiştirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
