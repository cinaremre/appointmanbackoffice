using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Owner.Subscriptions.Commands.CancelAutoPaymentMandate
{
    /// <summary>Otomatik ödeme talimatını iptal eder; kayıt silinmez.</summary>
    public class CancelAutoPaymentMandateCommand
        : IRequest<Result<AutoPaymentMandateDto>>
    {
        public Guid BusinessId { get; set; }
        public Guid MandateId { get; set; }
    }

    public class CancelAutoPaymentMandateCommandHandler
        : IRequestHandler<CancelAutoPaymentMandateCommand, Result<AutoPaymentMandateDto>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<AutoPaymentMandate> _mandateRepository;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeService _dateTime;

        public CancelAutoPaymentMandateCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<AutoPaymentMandate> mandateRepository,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork,
            IDateTimeService dateTime)
        {
            _businessRepository = businessRepository;
            _mandateRepository = mandateRepository;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<AutoPaymentMandateDto>> Handle(
            CancelAutoPaymentMandateCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<AutoPaymentMandateDto>.Failure(owned.Error!);

                var mandates = await _mandateRepository.FindAsync(
                    m => m.Id == request.MandateId
                        && m.BusinessId == request.BusinessId
                        && !m.IsDeleted,
                    cancellationToken);

                var mandate = mandates.FirstOrDefault();

                if (mandate is null)
                    return Result<AutoPaymentMandateDto>.Failure(
                        Error.NotFound("Ödeme talimatı", request.MandateId.ToString()));

                mandate.Cancel(_currentUser.UserId!.Value, _dateTime.UtcNow);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<AutoPaymentMandateDto>.Success(SubscriptionMapping.ToMandate(mandate));
            }
            catch (Exception ex)
            {
                return Result<AutoPaymentMandateDto>.Failure(
                    Error.Internal("Ödeme talimatı iptal edilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
