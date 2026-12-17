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
using Rezervise.Application.Common.Models;
using Rezervise.Domain.Common;

namespace Rezervise.Application.Features.Subscriptions.Commands.ChangeAddOnQuantity
{
    /// <summary>
    /// Yalnızca metered (mesaj kredili) eklentilerin adedini günceller.
    /// Kota, eklenti adedi × özellik varsayılan kotası olarak hesaplanır.
    /// </summary>
    public class ChangeAddOnQuantityCommand : IRequest<Result<AddOnDto>>
    {
        public Guid BusinessId { get; set; }
        public Guid AddOnId { get; set; }
        public int Quantity { get; set; }
    }

    public class ChangeAddOnQuantityCommandHandler
        : IRequestHandler<ChangeAddOnQuantityCommand, Result<AddOnDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IRepository<BusinessSubscription> _subscriptions;
        private readonly IRepository<SubscriptionPayment> _payments;
        private readonly IRepository<SubscriptionPaymentLine> _lines;
        private readonly IPaymentProvider _provider;
        private readonly IDateTimeService _clock;

        public ChangeAddOnQuantityCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<FeatureDefinition> featureRepository,
            IRepository<BusinessFeatureAddOn> addOnRepository,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork, IRepository<BusinessSubscription> subscriptions,
            IRepository<SubscriptionPayment> payments, IRepository<SubscriptionPaymentLine> lines,
            IPaymentProvider provider, IDateTimeService clock)
        {
            (_subscriptions, _payments, _lines, _provider, _clock) = (subscriptions, payments, lines, provider, clock);
            _businessRepository = businessRepository;
            _featureRepository = featureRepository;
            _addOnRepository = addOnRepository;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<AddOnDto>> Handle(
            ChangeAddOnQuantityCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<AddOnDto>.Failure(owned.Error!);

                if (request.Quantity < 1)
                    return Result<AddOnDto>.Failure(
                        Error.Validation("Eklenti adedi en az 1 olmalıdır."));

                return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
                {
                var addOn = await _addOnRepository.GetByIdAsync(request.AddOnId, cancellationToken);

                if (addOn is null || addOn.IsDeleted || addOn.BusinessId != request.BusinessId)
                    return Result<AddOnDto>.Failure(
                        Error.NotFound("Eklenti", request.AddOnId.ToString()));

                if (addOn.Status != BusinessFeatureAddOnStatus.Active)
                    return Result<AddOnDto>.Failure(
                        Error.BusinessRule("Yalnızca aktif eklentilerin adedi değiştirilebilir."));

                var features = await _featureRepository.FindAsync(
                    f => f.Id == addOn.FeatureId && !f.IsDeleted,
                    cancellationToken);

                var feature = features.FirstOrDefault();

                if (feature is null || feature.Unit != FeatureUnit.Message || !feature.DefaultQuota.HasValue)
                {
                    return Result<AddOnDto>.Failure(
                        Error.BusinessRule("Adet değişikliği yalnızca mesaj kredili (metered) eklentilerde yapılabilir."));
                }

                if (request.Quantity > int.MaxValue / Math.Max(1, feature.DefaultQuota.Value))
                    return Result<AddOnDto>.Failure(Error.Validation("Kota sınırı aşıldı."));
                var now = _clock.UtcNow;
                var subscription = (await _subscriptions.FindAsync(x => x.BusinessId == request.BusinessId && !x.IsDeleted, ct))
                    .Where(x => x.IsActiveAt(now)).OrderByDescending(x => x.StartAt).FirstOrDefault();
                if (subscription == null || addOn.EndsAt is not DateTime end || end <= now || addOn.CancelAtPeriodEnd)
                    return Result<AddOnDto>.Failure(Error.Conflict("Etkin abonelik ve yenilenen bir eklenti gerekli."));
                int delta = request.Quantity - addOn.Quantity;
                if (delta <= 0) addOn.ScheduleReduction(request.Quantity);
                else
                {
                    var start = subscription.CurrentPeriodStart ?? subscription.StartAt;
                    var fraction = Math.Min(1m, (decimal)(end - now).Ticks / Math.Max(1, (end - start).Ticks));
                    var unit = Money.Round(addOn.UnitNetAmount * fraction);
                    var net = Money.Round(unit * delta);
                    var gross = Money.Round(net + Money.VatFromNet(net, addOn.VatRate));
                    if (gross <= 0) return Result<AddOnDto>.Failure(Error.Conflict("Adet artışı için yeni dönemi bekleyin."));
                    var payment = new SubscriptionPayment(addOn.BusinessId, subscription.Id, null, net, addOn.VatRate,
                        gross, addOn.Currency, addOn.BillingPeriod, now, end, _provider.Name);
                    await _payments.AddAsync(payment, ct);
                    await _lines.AddAsync(new SubscriptionPaymentLine(payment.Id, SubscriptionPaymentLineType.Proration,
                        "Adet artışı - " + feature.Name, delta, unit, addOn.VatRate, addOn.FeatureId, addOn.Id), ct);
                    await _unitOfWork.SaveChangesAsync(ct);
                    var charge = await _provider.ChargeAsync(new PaymentChargeRequest(addOn.BusinessId, subscription.Id,
                        gross, addOn.Currency, $"Q-{addOn.Id:N}-{end.Ticks}-{request.Quantity}", "Eklenti adet artışı"), ct);
                    if (!charge.IsSuccess)
                    {
                        payment.MarkFailed(charge.ErrorMessage);
                        await _unitOfWork.SaveChangesAsync(ct);
                        return Result<AddOnDto>.Failure(SubscriptionErrors.ProviderFailure(charge.ErrorCode, charge.ErrorMessage));
                    }
                    payment.MarkPaid(charge.TransactionId, now);
                    addOn.ChangeQuantity(request.Quantity);
                }
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<AddOnDto>.Success(SubscriptionMapping.ToAddOn(addOn, feature));
                }, System.Data.IsolationLevel.Serializable, cancellationToken);
            }
            catch (DomainException ex)
            {
                return Result<AddOnDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<AddOnDto>.Failure(
                    Error.Internal("Eklenti adedi güncellenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
