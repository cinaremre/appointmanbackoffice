using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.BusinessSpecialClosures.Queries.GetBusinessSpecialClosures
{
    public class GetBusinessSpecialClosuresQueryHandler
        : IRequestHandler<GetBusinessSpecialClosuresQuery, Result<List<BusinessSpecialClosureDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessSpecialClosure> _closureRepository;
        private readonly ICurrentUserService _currentUser;

        public GetBusinessSpecialClosuresQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessSpecialClosure> closureRepository,
            ICurrentUserService currentUser)
        {
            _businessRepository = businessRepository;
            _closureRepository = closureRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<List<BusinessSpecialClosureDto>>> Handle(
            GetBusinessSpecialClosuresQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (_currentUser.UserId is null)
                    return Result<List<BusinessSpecialClosureDto>>.Failure(Error.Unauthorized());

                var business = await _businessRepository.GetByIdAsync(request.BusinessId, cancellationToken);
                if (business is null || business.IsDeleted)
                    return Result<List<BusinessSpecialClosureDto>>.Failure(
                        Error.NotFound("İşletme", request.BusinessId.ToString()));

                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<List<BusinessSpecialClosureDto>>.Failure(
                        Error.Forbidden("İşletme kapanışlarını görüntüleme yetkiniz yok."));

                var closures = await _closureRepository.FindAsync(
                    x => x.BusinessId == request.BusinessId && !x.IsDeleted,
                    cancellationToken);

                var items = closures.AsEnumerable();

                if (request.FromDate.HasValue)
                    items = items.Where(x => x.EndDate >= request.FromDate.Value.Date);

                if (request.ToDate.HasValue)
                    items = items.Where(x => x.StartDate <= request.ToDate.Value.Date);

                var dtos = items
                    .OrderBy(x => x.StartDate)
                    .ThenBy(x => x.StartTime)
                    .Select(x => new BusinessSpecialClosureDto
                    {
                        Id = x.Id,
                        BusinessId = x.BusinessId,
                        StartDate = x.StartDate,
                        EndDate = x.EndDate,
                        IsFullDay = x.IsFullDay,
                        StartTime = x.StartTime,
                        EndTime = x.EndTime,
                        Reason = x.Reason
                    })
                    .ToList();

                return Result<List<BusinessSpecialClosureDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<BusinessSpecialClosureDto>>.Failure(
                    Error.Internal("İşletme kapanışları getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
