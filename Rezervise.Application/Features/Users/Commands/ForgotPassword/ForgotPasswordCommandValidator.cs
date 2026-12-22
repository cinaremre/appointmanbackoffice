using Rezervise.Application.Common.Interfaces;
using FluentValidation;

namespace Rezervise.Application.Features.Users.Commands.ForgotPassword
{
    public class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
    {
        public ForgotPasswordCommandValidator(ILocalizationService localizer)
        {
            RuleFor(x => x.PhoneNumber)
                .NotEmpty()
                .WithMessage(localizer.Get("PasswordReset.PhoneNumberRequired"));
        }
    }
}
