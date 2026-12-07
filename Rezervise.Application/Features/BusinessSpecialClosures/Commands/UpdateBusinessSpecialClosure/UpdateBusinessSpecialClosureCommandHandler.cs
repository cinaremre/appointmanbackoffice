using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.BusinessSpecialClosures.Commands.UpdateBusinessSpecialClosure
{
    public class UpdateBusinessSpecialClosureCommandHandler
        : IRequestHandler<UpdateBusinessSpecialClosureCommand, Result<Guid>>
    {
        private readonly IRepository<BusinessSpecialClosure> _closureRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public UpdateBusinessSpecialClosureCommandHandler(
            IRepository<BusinessSpecialClosure> closureRepository,
            IRepository<Business> businessRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _closureRepository = closureRepository;
            _businessRepository = businessRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<Guid>> Handle(
            UpdateBusinessSpecialClosureCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (_currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized());

                var closure = await _closureRepository.GetByIdAsync(request.Id, cancellationToken);
                if (closure is null || closure.IsDeleted)
                    return Result<Guid>.Failure(Error.NotFound("İşletme kapanışı", request.Id.ToString()));

                var business = await _businessRepository.GetByIdAsync(closure.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", closure.BusinessId.ToString()));

                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(
                        Error.Forbidden("İşletme kapanışını güncelleme yetkiniz yok."));

                closure.Update(
                    request.StartDate,
                    request.EndDate,
                    request.IsFullDay,
                    request.StartTime,
                    request.EndTime,
                    request.Reason?.Trim());

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(closure.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(
                    Error.Internal("İşletme kapanışı güncellenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
