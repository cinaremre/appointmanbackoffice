using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Security;
using Rezervise.Domain.Enums;
using FluentValidation;

namespace Rezervise.Application.Features.Users.Commands.RegisterUser
{
    public class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
    {
        public RegisterUserCommandValidator(ILocalizationService localizer)
        {
            RuleFor(x => x.FirstName)
                .NotEmpty()
                .WithMessage(localizer.Get("Validation.FirstNameRequired"))
                .MinimumLength(2)
                .WithMessage(localizer.Get("Validation.FirstNameMinLength"))
                .MaximumLength(50)
                .WithMessage(localizer.Get("Validation.FirstNameMaxLength"));

            RuleFor(x => x.LastName)
                .NotEmpty()
                .WithMessage(localizer.Get("Validation.LastNameRequired"))
                .MinimumLength(2)
                .WithMessage(localizer.Get("Validation.LastNameMinLength"))
                .MaximumLength(50)
                .WithMessage(localizer.Get("Validation.LastNameMaxLength"));

            // E-posta tüm roller (işletme sahibi ve müşteri) için opsiyoneldir.
            // Gönderildiğinde format ve maksimum uzunluk doğrulanır; boş/null
            // değerler User.Email = null olarak kaydedilir.
            RuleFor(x => x.Email)
                .EmailAddress()
                .WithMessage(localizer.Get("Validation.EmailInvalid"))
                .MaximumLength(255)
                .WithMessage(localizer.Get("Validation.EmailMaxLength"))
                .When(x => !string.IsNullOrWhiteSpace(x.Email));

            RuleFor(x => x.PhoneNumber)
                .NotEmpty()
                .WithMessage(localizer.Get("Validation.PhoneNumberRequired"))
                .MinimumLength(10)
                .WithMessage(localizer.Get("Validation.PhoneNumberMinLength"))
                .MaximumLength(15)
                .WithMessage(localizer.Get("Validation.PhoneNumberMaxLength"));

            // Parola politikası tek kaynaktan (PasswordPolicy) gelir; API yüzeyi ile
            // uygulama katmanı arasında sapma olamaz.
            RuleFor(x => x.Password)
                .NotEmpty()
                .WithMessage(localizer.Get("Validation.PasswordRequired"))
                .MinimumLength(PasswordPolicy.MinimumLength)
                .WithMessage(localizer.Get("Validation.PasswordMinLength"))
                .MaximumLength(PasswordPolicy.MaximumLength)
                .WithMessage(localizer.Get("Validation.PasswordMaxLength"))
                .Must(PasswordPolicy.IsStrong)
                .WithMessage(localizer.Get("Validation.PasswordComplexity"));

            // Yalnızca self-assignable roller kabul edilir: Admin/SuperAdmin istemciden atanamaz.
            RuleFor(x => x.Role)
                .IsInEnum()
                .WithMessage(localizer.Get("Validation.RoleInvalid"))
                .Must(SelfAssignableRoles.IsSelfAssignable)
                .WithMessage(localizer.Get("Validation.RoleNotSelfAssignable"));

            RuleFor(x => x.DateOfBirth)
                .Must(date => !date.HasValue || date.Value < DateTime.UtcNow.AddYears(-18))
                .WithMessage(localizer.Get("Validation.DateOfBirthMinAge"));

            RuleFor(x => x.CityId)
                .GreaterThan(0)
                .When(x => x.CityId.HasValue)
                .WithMessage(localizer.Get("Address.CityIdInvalid"));

            RuleFor(x => x.DistrictId)
                .GreaterThan(0)
                .When(x => x.DistrictId.HasValue)
                .WithMessage(localizer.Get("Address.DistrictIdInvalid"));

            // Dil kodu isteğe bağlıdır; boş ise domain varsayılanı ("tr") uygulanır.
            RuleFor(x => x.FcmToken)
                .Must(token => string.IsNullOrWhiteSpace(token)
                               || (token.Trim().Length >= 40 && token.Trim().Length <= 512))
                .WithMessage(localizer.Get("DeviceToken.TokenLength"));

            RuleFor(x => x.FcmPlatform)
                .NotNull()
                .WithMessage(localizer.Get("DeviceToken.PlatformRequired"))
                .When(x => !string.IsNullOrWhiteSpace(x.FcmToken));

            RuleFor(x => x.FcmPlatform)
                .Must(platform => platform is null || Enum.IsDefined(typeof(EnumDevicePlatform), platform.Value))
                .WithMessage(localizer.Get("DeviceToken.PlatformRequired"));

            RuleFor(x => x.LanguageCode)
                .Must(code => string.IsNullOrWhiteSpace(code)
                              || code.Trim().ToLowerInvariant() is "tr" or "en")
                .WithMessage(localizer.Get("Validation.LanguageCodeUnsupported"));
        }
    }
}
