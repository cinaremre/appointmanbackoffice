using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Businesses.Commands.UpdateBusiness
{
    public class UpdateBusinessCommandHandler : IRequestHandler<UpdateBusinessCommand, Result<Guid>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<BusinessCategory> _businessCategoryRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public UpdateBusinessCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<BusinessCategory> businessCategoryRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _businessRepository = businessRepository;
            _businessCategoryRepository = businessCategoryRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<Guid>> Handle(UpdateBusinessCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. İşletme kontrolü
                var business = await _businessRepository.GetByIdAsync(request.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", request.BusinessId.ToString()));

                // 2. Yetki kontrolü - JWT'den çözülen işletme sahibi veya yönetici mi?
                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(Error.Unauthorized("Bu işletmeyi güncelleme yetkiniz yok."));

                // 3. Aynı isimde başka işletme var mi?
                var existingBusinesses = await _businessRepository.FindAsync(
                    b => b.Name == request.Name && b.Id != request.BusinessId && !b.IsDeleted,
                    cancellationToken);

                if (existingBusinesses.Any())
                    return Result<Guid>.Failure(Error.Conflict("Bu isimde bir işletme zaten mevcut."));

                // 4. Bilgileri güncelle
                business.SetName(request.Name);
                business.SetDescription(request.Description);
                business.UpdateBusinessType(request.BusinessType);
                business.UpdateContactInfo(request.PhoneNumber, request.Email, request.WebsiteUrl);
                business.UpdateAddress(request.Address);

                if (!string.IsNullOrEmpty(request.LogoUrl))
                    business.UpdateLogo(request.LogoUrl);

                // 4.1. Kategori ataması: istemci gönderdiyse o, göndermediyse ve
                //      kayıtta kategori yoksa işletme tipine karşılık gelen kök kategori.
                BusinessCategory? category = null;

                if (request.CategoryId.HasValue)
                {
                    category = await _businessCategoryRepository.GetByIdAsync(
                        request.CategoryId.Value, cancellationToken);

                    if (category is null || category.IsDeleted)
                        return Result<Guid>.Failure(
                            Error.NotFound("Kategori", request.CategoryId.Value.ToString()));
                }
                else if (business.CategoryId is null)
                {
                    var rootCategories = await _businessCategoryRepository.FindAsync(
                        c => !c.IsDeleted &&
                             c.ParentCategoryId == null &&
                             c.CorrespondingBusinessType == request.BusinessType,
                        cancellationToken);

                    category = rootCategories.FirstOrDefault();
                }

                if (category is not null)
                    business.SetCategory(category);

                // 5. Kaydet
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(business.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("İşletme güncellenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}