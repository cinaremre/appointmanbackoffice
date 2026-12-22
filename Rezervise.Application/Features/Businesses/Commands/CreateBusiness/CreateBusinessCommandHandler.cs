using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Businesses.Commands.CreateBusiness
{
    public class CreateBusinessCommandHandler : IRequestHandler<CreateBusinessCommand, Result<Guid>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<BusinessCategory> _businessCategoryRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IRepository<SubscriptionPlan>? _planRepository;
        private readonly IRepository<BusinessSubscription>? _subscriptionRepository;
        private readonly ISubscriptionPricingService? _pricing;
        private readonly IDateTimeService? _dateTime;

        public CreateBusinessCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<User> userRepository,
            IRepository<BusinessCategory> businessCategoryRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IRepository<SubscriptionPlan>? planRepository = null,
            IRepository<BusinessSubscription>? subscriptionRepository = null,
            ISubscriptionPricingService? pricing = null,
            IDateTimeService? dateTime = null)
        {
            _businessRepository = businessRepository;
            _userRepository = userRepository;
            _businessCategoryRepository = businessCategoryRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _planRepository = planRepository;
            _subscriptionRepository = subscriptionRepository;
            _pricing = pricing;
            _dateTime = dateTime;
        }

        public async Task<Result<Guid>> Handle(CreateBusinessCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 0. İşletme yalnızca kendisi veya yönetici adına oluşturulabilir.
                //    Sahip ID'si gövdeden değil, JWT kimliğinden doğrulanır.
                if (!CallerAuthorization.CanActAsUser(_currentUser, request.OwnerId))
                    return Result<Guid>.Failure(
                        Error.Unauthorized("Başka kullanıcı adına işletme oluşturma yetkiniz yok."));

                // 1. Kullanıcı kontrolü
                var user = await _userRepository.GetByIdAsync(request.OwnerId, cancellationToken);
                if (user is null)
                    return Result<Guid>.Failure(Error.NotFound("Kullanıcı", request.OwnerId.ToString()));

                // 2. Aynı isimde işletme var mi?
                var existingBusinesses = await _businessRepository.FindAsync(
                    b => b.Name == request.Name && !b.IsDeleted,
                    cancellationToken);

                if (existingBusinesses.Any())
                    return Result<Guid>.Failure(Error.Conflict("Bu isimde bir işletme zaten mevcut."));

                // 3. Domain entity oluştur
                var business = new Business(
                    request.Name,
                    request.BusinessType,
                    request.Address,
                    request.PhoneNumber,
                    request.Email,
                    request.OwnerId);

                // 4. Opsiyonel alanları doldur
                if (!string.IsNullOrEmpty(request.Description))
                    business.SetDescription(request.Description);

                if (!string.IsNullOrEmpty(request.WebsiteUrl))
                    business.UpdateContactInfo(request.PhoneNumber, request.Email, request.WebsiteUrl);

                if (!string.IsNullOrEmpty(request.LogoUrl))
                    business.UpdateLogo(request.LogoUrl);

                // 5. Kategori ataması
                BusinessCategory? category = null;

                if (request.CategoryId.HasValue)
                {
                    category = await _businessCategoryRepository.GetByIdAsync(
                        request.CategoryId.Value, cancellationToken);

                    if (category is null || category.IsDeleted)
                        return Result<Guid>.Failure(
                            Error.NotFound("Kategori", request.CategoryId.Value.ToString()));
                }
                else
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

                // 6. İşletme genel çalışma saatleri (opsiyonel).
                if (request.WorkingHours is { Count: > 0 })
                {
                    foreach (var input in request.WorkingHours)
                    {
                        var workingHour = new WorkingHour(
                            input.DayOfWeek, input.StartTime, input.EndTime, business.Id);

                        if (input.IsClosed)
                            workingHour.Close();

                        business.AddWorkingHour(workingHour);
                    }
                }

                // 7. Sahibi otomatik olarak çalışan listesine ekle (randevu vermesi
                //    zorunlu değildir; çalışma saati yalnızca istenirse kopyalanır).
                var ownerEmployee = new Employee(
                    user.FirstName,
                    user.LastName,
                    user.PhoneNumber,
                    business.Id);

                ownerEmployee.SetTitle("İşletme Sahibi");
                ownerEmployee.LinkToUser(user);
                business.AddEmployee(ownerEmployee);

                //    Varsayılan: işletme çalışma saatleri sahibin çalışma saati olur.
                //    flag false ise sahip için çalışma saati oluşturulmaz ve sahip
                //    randevu vermez (IsAvailableForBooking=false).
                if (request.OwnerWorksWithBusinessHours != false && business.WorkingHours.Count > 0)
                {
                    foreach (var businessHour in business.WorkingHours)
                    {
                        var ownerHour = new EmployeeWorkingHour(
                            ownerEmployee.Id,
                            businessHour.DayOfWeek,
                            businessHour.StartTime,
                            businessHour.EndTime);

                        if (businessHour.IsClosed)
                            ownerHour.Close();

                        ownerEmployee.AddWorkingHour(ownerHour);
                    }
                }
                else
                {
                    ownerEmployee.MakeUnavailableForBooking();
                }

                // 8. İşletme oluşturulurken paket seçildiyse deneme aboneliği
                //    başlat. Personel limiti bu paketten uygulanır.
                if (request.PlanId.HasValue)
                {
                    if (_planRepository is null
                        || _subscriptionRepository is null
                        || _pricing is null)
                    {
                        return Result<Guid>.Failure(
                            Error.Internal("Abonelik altyapısı yapılandırılmadı."));
                    }

                    var plan = await _planRepository.GetByIdAsync(request.PlanId.Value, cancellationToken);

                    if (plan is null || plan.IsDeleted)
                        return Result<Guid>.Failure(
                            Error.NotFound("Paket", request.PlanId.Value.ToString()));

                    if (!plan.IsActive)
                        return Result<Guid>.Failure(Error.BusinessRule("Seçilen paket aktif değil."));

                    var now = _dateTime?.UtcNow ?? DateTime.UtcNow;
                    var trialDays = await _pricing.GetDefaultTrialDaysAsync(cancellationToken);
                    var trialEndsAt = now.AddDays(trialDays);

                    var subscription = new BusinessSubscription(
                        business.Id,
                        plan.Id,
                        now,
                        trialEndsAt,
                        EnumBillingPeriod.Monthly);

                    subscription.StartTrial(trialEndsAt, now);

                    await _subscriptionRepository.AddAsync(subscription, cancellationToken);
                }

                // 9. Benzersiz web adresi (slug) üret ve kaydet. Aynı isimden
                //    birden fazla işletme olabilir; çakışmada -2, -3 ... eklenir.
                //    Eş zamanlı oluşturmada unique index ihlali yakalanıp bir
                //    sonraki aday denenir.
                var slugPrefix = BusinessSlug.GetCollisionPrefix(request.Name);
                var attemptedSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                async Task<string> ResolveSlugAsync()
                {
                    var existing = await _businessRepository.FindAsync(
                        b => b.Slug.StartsWith(slugPrefix),
                        cancellationToken);

                    return BusinessSlug.GenerateUnique(
                        request.Name,
                        existing.Select(b => b.Slug).Concat(attemptedSlugs));
                }

                business.SetSlug(await ResolveSlugAsync());
                await _businessRepository.AddAsync(business, cancellationToken);

                for (var attempt = 0; ; attempt++)
                {
                    try
                    {
                        await _unitOfWork.SaveChangesAsync(cancellationToken);
                        break;
                    }
                    catch (DuplicateKeyException ex)
                        when (ex.IndexName == "UX_Businesses_Slug" && attempt < 8)
                    {
                        attemptedSlugs.Add(business.Slug);
                        business.SetSlug(await ResolveSlugAsync());
                    }
                }

                return Result<Guid>.Success(business.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("İşletme oluşturulurken bir hata oluştu.", ex.Message));
            }
        }
    }
}
