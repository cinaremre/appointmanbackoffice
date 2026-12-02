using FluentValidation;

namespace Rezervise.Application.Features.Employees.Commands.UpdateEmployeeAccount
{
    public class UpdateEmployeeAccountCommandValidator : AbstractValidator<UpdateEmployeeAccountCommand>
    {
        public UpdateEmployeeAccountCommandValidator()
        {
            RuleFor(x => x.EmployeeId)
                .NotEmpty()
                .WithMessage("Çalışan ID boş olamaz.");

            RuleFor(x => x.OwnerId)
                .NotEmpty()
                .WithMessage("Sahip ID boş olamaz.");

            RuleFor(x => x)
                .Must(x => !string.IsNullOrWhiteSpace(x.Email) || !string.IsNullOrWhiteSpace(x.Password))
                .WithMessage("Güncellenecek en az bir alan (kullanıcı adı veya şifre) gönderilmelidir.");

            RuleFor(x => x.Email)
                .EmailAddress()
                .When(x => !string.IsNullOrWhiteSpace(x.Email))
                .WithMessage("Geçersiz kullanıcı adı (e-posta) formatı.");

            RuleFor(x => x.Password)
                .MinimumLength(6)
                .When(x => !string.IsNullOrWhiteSpace(x.Password))
                .WithMessage("Şifre en az 6 karakter olmalıdır.");
        }
    }
}
