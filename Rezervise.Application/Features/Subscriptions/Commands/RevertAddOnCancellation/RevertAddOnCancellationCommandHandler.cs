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

namespace Rezervise.Application.Features.Subscriptions.Commands.RevertAddOnCancellation
{
    /// <summary>Dönem sonunda iptali planlanan eklentinin iptalini geri alır.</summary>
    public class RevertAddOnCancellationCommand : IRequest<Result<AddOnDto>>
    {
        public Guid BusinessId { get; set; }
        public Guid AddOnId { get; set; }
    }

    public class RevertAddOnCancellationCommandHandler
        : IRequestHandler<RevertAddOnCancellationCommand, Result<AddOnDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessFeatureAddOn> _addOnRepository;
        private readonly IRepository<FeatureDefinition> _featureRepository;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;

        public RevertAddOnCancellationCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessFeatureAddOn> addOnRepository,
            IRepository<FeatureDefinition> featureRepository,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork)
        {
            _businessRepository = businessRepository;
            _addOnRepository = addOnRepository;
            _featureRepository = featureRepository;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<AddOnDto>> Handle(
            RevertAddOnCancellationCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<AddOnDto>.Failure(owned.Error!);

                var addOn = await _addOnRepository.GetByIdAsync(request.AddOnId, cancellationToken);

                if (addOn is null || addOn.IsDeleted || addOn.BusinessId != request.BusinessId)
                    return Result<AddOnDto>.Failure(
                        Error.NotFound("Eklenti", request.AddOnId.ToString()));

                if (addOn.Status is BusinessFeatureAddOnStatus.Cancelled or BusinessFeatureAddOnStatus.Expired
                    || !addOn.CancelAtPeriodEnd)
                    return Result<AddOnDto>.Failure(
                        Error.BusinessRule("Eklenti için planlanmış bir iptal bulunmuyor."));

                addOn.CancelScheduled();
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                var features = await _featureRepository.FindAsync(
                    f => f.Id == addOn.FeatureId && !f.IsDeleted,
                    cancellationToken);

                return Result<AddOnDto>.Success(
                    SubscriptionMapping.ToAddOn(addOn, features.FirstOrDefault()));
            }
            catch (DomainException ex)
            {
                return Result<AddOnDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<AddOnDto>.Failure(
                    Error.Internal("Eklenti iptali geri alınırken bir hata oluştu.", ex.Message));
            }
        }
    }
}
