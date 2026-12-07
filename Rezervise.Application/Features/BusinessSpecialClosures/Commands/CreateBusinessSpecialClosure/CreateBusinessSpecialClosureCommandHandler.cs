using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.BusinessSpecialClosures.Commands.CreateBusinessSpecialClosure
{
    public class CreateBusinessSpecialClosureCommandHandler
        : IRequestHandler<CreateBusinessSpecialClosureCommand, Result<Guid>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessSpecialClosure> _closureRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CreateBusinessSpecialClosureCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSpecialClosure> closureRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _businessRepository = businessRepository;
            _closureRepository = closureRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<Guid>> Handle(
            CreateBusinessSpecialClosureCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (_currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized());

                var business = await _businessRepository.GetByIdAsync(request.BusinessId, cancellationToken);
                if (business is null || business.IsDeleted)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", request.BusinessId.ToString()));

                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(
                        Error.Forbidden("İşletme kapanışı tanımlama yetkiniz yok."));

                var closure = new BusinessSpecialClosure(
                    business.Id,
                    request.StartDate,
                    request.EndDate,
                    request.IsFullDay,
                    request.StartTime,
                    request.EndTime,
                    request.Reason?.Trim());

                await _closureRepository.AddAsync(closure, cancellationToken);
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
                    Error.Internal("İşletme kapanışı eklenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
