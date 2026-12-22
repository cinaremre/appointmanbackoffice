using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Common.Errors;
using Rezervise.Application.Common.Helpers;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Common.Security;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using Rezervise.Domain.ValueObjects;
using MediatR;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Rezervise.Application.Features.Users.Commands.RegisterUser
{
    public class RegisterUserCommandHandler : IRequestHandler<RegisterUserCommand, Result<Guid>>
    {
        private readonly IRepository<User> _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly RezerviseMetrics _metrics;
        private readonly IEmailQueue _emailQueue;
        private readonly EmailOptions _emailOptions;
        private readonly ILocalizationService _localizationService;
        private readonly IOtpCodeService _otpCodeService;
        private readonly ISmsCodeSender _smsCodeSender;
        private readonly IDateTimeService _dateTimeService;
        private readonly IRepository<DeviceToken>? _deviceTokens;

        /// <summary>Telefon tekilliğini sağlayan veritabanı index adı.</summary>
        private const string PhoneIndexName = "UX_Users_PhoneNumber";

        /// <summary>E-posta tekilliğini sağlayan veritabanı index adı.</summary>
        private const string EmailIndexName = "UX_Users_Email";

        public RegisterUserCommandHandler(
            IRepository<User> userRepository,
            IUnitOfWork unitOfWork,
            RezerviseMetrics metrics,
            IEmailQueue emailQueue,
            EmailOptions emailOptions,
            ILocalizationService localizationService,
            IOtpCodeService otpCodeService,
            ISmsCodeSender smsCodeSender,
            IDateTimeService dateTimeService,
            IRepository<DeviceToken>? deviceTokens = null)
        {
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
            _metrics = metrics;
            _emailQueue = emailQueue;
            _emailOptions = emailOptions;
            _localizationService = localizationService;
            _otpCodeService = otpCodeService;
            _smsCodeSender = smsCodeSender;
            _dateTimeService = dateTimeService;
            _deviceTokens = deviceTokens;
        }

        public async Task<Result<Guid>> Handle(RegisterUserCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Email kontrolü
                //    Tüm rollerde e-posta opsiyoneldir: boş/null/whitespace
                //    geldiğinde User.Email null olarak kalır. Gönderildiğinde
                //    Email value object format doğrulamasını uygular.
                var email = string.IsNullOrWhiteSpace(request.Email)
                    ? null
                    : new Email(request.Email);

                // E-postasız müşteri kaydında email null'dır; "Email == null" sorgusu
                // EF'te "Email IS NULL" olarak tercüme edilip önceki e-postasız müşteriyi
                // bulur ve ikinci kaydı haksız yere CONFLICT ile reddederdi. Bu yüzden
                // e-posta benzersizlik kontrolü yalnızca e-posta verilmişse yapılır;
                // null'lar DB'deki filtreli unique index (IS NOT NULL) ile çakışmaz.
                if (email is not null)
                {
                    var existingUserByEmail = await _userRepository.FindAsync(
                        u => u.Email == email && !u.IsDeleted,
                        cancellationToken);

                    if (existingUserByEmail.Any())
                        return Result<Guid>.Failure(Error.Conflict("User.EmailTaken"));
                }

                // 2. Telefon kontrolü
                var phone = new PhoneNumber(request.PhoneNumber);
                var existingUserByPhone = await _userRepository.FindAsync(
                    u => u.PhoneNumber == phone && !u.IsDeleted,
                    cancellationToken);

                if (existingUserByPhone.Any())
                    return Result<Guid>.Failure(Error.Conflict("User.PhoneTaken"));

                // 3. Yetkilendirme: istemci yalnızca self-assignable rolleri talep edebilir.
                //    Admin / SuperAdmin / Moderator gibi roller yalnızca yönetici tarafından atanır.
                if (!SelfAssignableRoles.IsSelfAssignable(request.Role))
                    return Result<Guid>.Failure(Error.Forbidden("Validation.RoleNotSelfAssignable"));

                // 4. Domain entity oluştur
                var user = new User(
                    request.FirstName,
                    request.LastName,
                    email,
                    phone,
                    request.Role);

                // 4. Şifre haşhle (BCrypt)
                var passwordHash = BCryptNet.HashPassword(request.Password);
                user.SetPasswordHash(passwordHash);

                if (request.DateOfBirth.HasValue)
                {
                    user.SetDateOfBirth(request.DateOfBirth);
                }

                // 5. Konum bilgisi (il / ilçe) - aramalarda varsayılan konum olarak kullanılır
                if (request.CityId.HasValue || request.DistrictId.HasValue)
                {
                    user.UpdateLocation(request.CityId, request.DistrictId);
                }

                // 6. Dil tercihi - boş gelirse domain varsayılanı ("tr") korunur
                if (!string.IsNullOrWhiteSpace(request.LanguageCode))
                {
                    user.SetLanguageCode(request.LanguageCode);
                }

                // 7. Kaydet
                await _userRepository.AddAsync(user, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // 7b. Üyelikle gelen FCM token'i bu kullanıcının cihaz kaydına yazılır.
                await RegisterDeviceTokenAsync(user, request, cancellationToken);

                // 8. E-posta doğrulama token'i. Ham değer yalnızca e-postada yer alır;
                //    veritabanında SHA-256 hash'i saklanır ve token tek kullanımlıktır.
                //    E-postası olmayan kullanıcılarda doğrulanacak adres yoktur;
                //    token üretilmez, akış telefon OTP doğrulaması üzerinden ilerler.
                string? rawVerificationToken = null;

                if (user.Email is not null)
                {
                    rawVerificationToken = Guid.NewGuid().ToString("N");

                    user.IssueEmailVerificationToken(
                        RefreshTokenHasher.Hash(rawVerificationToken),
                        DateTime.UtcNow.AddHours(_emailOptions.TokenLifetimeHours),
                        DateTime.UtcNow);

                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                }

                _metrics.RecordUserRegistered(user.Role.ToString());

                // 9. Doğrulama e-postası kuyruğa verilir; gönderim arka planda yapılır.
                //    Gönderim hatası kaydı başarısız göstermemelidir.
                if (rawVerificationToken is not null)
                    TryQueueVerificationEmail(user, rawVerificationToken);

                // 10. Telefon doğrulama kodu üretilir ve gönderilir. OTP doğrulandığında
                //     kullanıcı aktifleşir ve giriş yapabilir (e-posta doğrulaması korunur).
                await TrySendPhoneVerificationCode(user, cancellationToken);

                return Result<Guid>.Success(user.Id);
            }
            catch (DuplicateKeyException ex)
            {
                // Es zamanlı iki kayıt denemesinde ikincisi unique index'e takılır.
                // Hangi alanın çakıştığı index adından okunur; boylece istemci
                // "telefon kayıtlı" ile "e-posta kayıtlı" durumunu ayırt edebilir.
                return Result<Guid>.Failure(ex.IndexName switch
                {
                    PhoneIndexName => Error.Conflict("User.PhoneTaken"),
                    EmailIndexName => Error.Conflict("User.EmailTaken"),
                    _ => ConcurrencyErrors.DuplicateRegistration()
                });
            }
            catch (ConcurrencyConflictException)
            {
                return Result<Guid>.Failure(ConcurrencyErrors.ConcurrencyConflict());
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Key));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("User.RegisterFailed", ex.Message));
            }
        }

        /// <summary>
        /// Üyelik sırasında gelen FCM token'ini kullanıcıya bağlı cihaz kaydı olarak
        /// yazar. Aynı token başka bir hesapta kayıtlıysa (cihaz hesap değiştirdi)
        /// eski kayıt pasifleştirilir; böylece bildirimler iki hesaba gitmez.
        /// </summary>
        private async Task RegisterDeviceTokenAsync(User user, RegisterUserCommand request, CancellationToken cancellationToken)
        {
            if (_deviceTokens is null
                || string.IsNullOrWhiteSpace(request.FcmToken)
                || request.FcmPlatform is null)
                return;

            var token = request.FcmToken.Trim();
            var now = _dateTimeService.UtcNow;

            var otherAccounts = await _deviceTokens.FindAsync(
                d => d.Token == token && d.UserId != user.Id && !d.IsDeleted,
                cancellationToken);

            foreach (var device in otherAccounts)
                device.Deactivate();

            await _deviceTokens.AddAsync(
                new DeviceToken(user.Id, token, request.FcmPlatform.Value, now),
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        /// <summary>
        /// Telefon doğrulama kodunu üretir ve SMS hattına bırakır. Gönderim veya
        /// yapılandırma hatası kayıt akışını bozmaz; kullanıcı kodu yeniden isteyebilir.
        /// </summary>
        /// <param name="user">Kodu alacak kullanıcı.</param>
        /// <param name="cancellationToken">İptal token'i.</param>
        private async Task TrySendPhoneVerificationCode(User user, CancellationToken cancellationToken)
        {
            try
            {
                var code = _otpCodeService.IssueCode(user, _dateTimeService.UtcNow);

                await _unitOfWork.SaveChangesAsync(cancellationToken);
                await _smsCodeSender.SendAsync(user.PhoneNumber.Value, code, cancellationToken);
            }
            catch (Exception)
            {
                // SMS/OTP hatası kullanıcı oluşturmayı geri almaz.
            }
        }

        /// <summary>
        /// Doğrulama e-postasını kuyruğa bırakır. Kuyruk veya şablon hatası
        /// kayıt akışını bozmaz: kullanıcı daha sonra yeniden gönderim isteyebilir.
        /// </summary>
        /// <param name="user">Doğrulanacak kullanıcı.</param>
        /// <param name="rawToken">E-postaya yazılacak ham (hash'lenmemiş) token.</param>
        private void TryQueueVerificationEmail(User user, string rawToken)
        {
            // E-postası olmayan kullanıcılar için doğrulama e-postası gönderilmez.
            if (user.Email is null)
                return;

            if (string.IsNullOrWhiteSpace(_emailOptions.VerificationLinkBaseUrl))
                return;

            try
            {
                var link = EmailVerificationLinkBuilder.Build(_emailOptions.VerificationLinkBaseUrl, rawToken);

                _emailQueue.TryEnqueue(new EmailMessage
                {
                    To = user.Email,
                    Subject = _localizationService.Get("Email.VerifySubject"),
                    HtmlBody = _localizationService.Get("Email.VerifyBody", link)
                });
            }
            catch (Exception)
            {
                // E-posta hatası kullanıcı oluşturmayı geri almaz; idempotent yeniden gönderim vardır.
            }
        }
    }
}