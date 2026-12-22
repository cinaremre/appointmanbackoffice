using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Security;
using FluentValidation;

namespace Rezervise.Application.Features.Users.Commands.ResetPassword
{
    public class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
    {
        public ResetPasswordCommandValidator(ILocalizationService localizer)
        {
            RuleFor(x => x.PhoneNumber)
                .NotEmpty()
                .WithMessage(localizer.Get("PasswordReset.PhoneNumberRequired"));

            RuleFor(x => x.Code)
                .NotEmpty()
                .WithMessage(localizer.Get("PasswordReset.CodeRequired"));

            RuleFor(x => x.NewPassword)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .WithMessage(localizer.Get("PasswordReset.NewPasswordRequired"))
                .MinimumLength(PasswordPolicy.MinimumLength)
                .WithMessage(localizer.Get("PasswordReset.WeakPassword"))
                .MaximumLength(PasswordPolicy.MaximumLength)
                .WithMessage(localizer.Get("PasswordReset.WeakPassword"))
                .Must(PasswordPolicy.IsStrong)
                .WithMessage(localizer.Get("PasswordReset.WeakPassword"));
        }
    }
}
