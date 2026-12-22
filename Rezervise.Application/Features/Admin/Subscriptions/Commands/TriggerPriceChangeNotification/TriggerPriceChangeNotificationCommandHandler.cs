using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Commands.TriggerPriceChangeNotification
{
    /// <summary>
    /// Aylık fiyat değişikliğinden etkilenecek abonelere push tetikler.
    /// Bildirim kayıtları da yazılır; cihazı olmayan abone sayılmaz.
    /// </summary>
    public class TriggerPriceChangeNotificationCommand
        : IRequest<Result<PriceChangeNotificationResultDto>>
    {
        public Guid PlanId { get; set; }
        public EnumBillingPeriod BillingPeriod { get; set; } = EnumBillingPeriod.Monthly;
        public DateTime? EffectiveFrom { get; set; }
        public string? Message { get; set; }
    }

    public class TriggerPriceChangeNotificationCommandHandler
        : IRequestHandler<TriggerPriceChangeNotificationCommand, Result<PriceChangeNotificationResultDto>>
    {
        private readonly IRepository<SubscriptionPlan> _planRepository;
        private readonly IRepository<BusinessSubscription> _subscriptionRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Notification> _notificationRepository;
        private readonly IRepository<DeviceToken> _deviceTokenRepository;
        private readonly IPushQueue _pushQueue;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;
        private readonly IDateTimeService _dateTime;

        public TriggerPriceChangeNotificationCommandHandler(
            IRepository<SubscriptionPlan> planRepository,
            IRepository<BusinessSubscription> subscriptionRepository,
            IRepository<Business> businessRepository,
            IRepository<Notification> notificationRepository,
            IRepository<DeviceToken> deviceTokenRepository,
            IPushQueue pushQueue,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext,
            IDateTimeService dateTime)
        {
            _planRepository = planRepository;
            _subscriptionRepository = subscriptionRepository;
            _businessRepository = businessRepository;
            _notificationRepository = notificationRepository;
            _deviceTokenRepository = deviceTokenRepository;
            _pushQueue = pushQueue;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
            _dateTime = dateTime;
        }

        public async Task<Result<PriceChangeNotificationResultDto>> Handle(
            TriggerPriceChangeNotificationCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var plan = await _planRepository.GetByIdAsync(request.PlanId, cancellationToken);

                if (plan is null)
                    return Result<PriceChangeNotificationResultDto>.Failure(
                        Error.NotFound("Plan", request.PlanId.ToString()));

                var now = _dateTime.UtcNow;

                var subscriptions = await _subscriptionRepository.FindAsync(
                    s => s.PlanId == request.PlanId
                        && s.BillingPeriod == request.BillingPeriod
                        && !s.IsDeleted
                        && (s.Status == EnumSubscriptionStatus.Trial
                            || s.Status == EnumSubscriptionStatus.Active
                            || s.Status == EnumSubscriptionStatus.PastDue),
                    cancellationToken);

                var affected = subscriptions
                    .Where(s => s.IsActiveAt(now))
                    .ToList();

                if (affected.Count == 0)
                {
                    return Result<PriceChangeNotificationResultDto>.Success(
                        new PriceChangeNotificationResultDto
                        {
                            PlanId = request.PlanId,
                            AffectedSubscriptionCount = 0,
                            NotifiedSubscriptionCount = 0
                        });
                }

                var businessIds = affected.Select(s => s.BusinessId).Distinct().ToArray();

                var businesses = await _businessRepository.FindAsync(
                    b => businessIds.Contains(b.Id), cancellationToken);

                var userIds = businesses.Select(b => b.OwnerId).Distinct().ToArray();

                var deviceTokens = await _deviceTokenRepository.FindAsync(
                    t => userIds.Contains(t.UserId) && t.IsActive, cancellationToken);

                var tokensByUser = deviceTokens
                    .GroupBy(t => t.UserId)
                    .ToDictionary(g => g.Key, g => g.ToList());

                var effectiveFrom = request.EffectiveFrom ?? now;
                var title = "Abonelik fiyat değişikliği";
                var message = string.IsNullOrWhiteSpace(request.Message)
                    ? $"{plan.Name} aylık aboneliğinizin fiyatı {effectiveFrom:dd.MM.yyyy} tarihinden itibaren güncellenecek. Yıllık aboneliğe geçerek zamdan etkilenmeyin."
                    : request.Message!;

                var notifiedCount = 0;

                foreach (var business in businesses)
                {
                    var notification = new Notification(
                        business.OwnerId,
                        title,
                        message,
                        EnumNotificationType.Subscription,
                        actionUrl: "/subscription");

                    await _notificationRepository.AddAsync(notification, cancellationToken);

                    if (!tokensByUser.TryGetValue(business.OwnerId, out var tokens) || tokens.Count == 0)
                        continue;

                    foreach (var token in tokens)
                    {
                        var enqueued = await _pushQueue.EnqueueAsync(new PushMessage
                        {
                            Token = token.Token,
                            UserId = business.OwnerId,
                            Title = title,
                            Body = message.Length > 160 ? message[..160] : message,
                            Data = new Dictionary<string, string>
                            {
                                ["type"] = "subscription.price_change",
                                ["planId"] = plan.Id.ToString()
                            }
                        }, cancellationToken);

                        if (enqueued)
                            notifiedCount++;
                    }
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink,
                    _auditContext,
                    _currentUser.UserId,
                    null,
                    "SubscriptionPlan",
                    plan.Id.ToString(),
                    "PriceChangeNotification",
                    oldValues: null,
                    newValues: $"Affected={affected.Count}; Notified={notifiedCount}; EffectiveFrom={effectiveFrom:O}",
                    reason: null,
                    cancellationToken);

                return Result<PriceChangeNotificationResultDto>.Success(
                    new PriceChangeNotificationResultDto
                    {
                        PlanId = plan.Id,
                        AffectedSubscriptionCount = affected.Count,
                        NotifiedSubscriptionCount = notifiedCount
                    });
            }
            catch (DomainException ex)
            {
                return Result<PriceChangeNotificationResultDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<PriceChangeNotificationResultDto>.Failure(
                    Error.Internal("Fiyat değişikliği bildirimi gönderilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
