using FluentValidation;

namespace Rezervise.Application.Features.Employees.Commands.LinkEmployeeAccount
{
    public class LinkEmployeeAccountCommandValidator : AbstractValidator<LinkEmployeeAccountCommand>
    {
        public LinkEmployeeAccountCommandValidator()
        {
            RuleFor(x => x.EmployeeId)
                .NotEmpty()
                .WithMessage("Çalışan ID boş olamaz.");

            RuleFor(x => x.OwnerId)
                .NotEmpty()
                .WithMessage("Sahip ID boş olamaz.");

            RuleFor(x => x.Email)
                .NotEmpty()
                .WithMessage("Kullanıcı adı (e-posta) boş olamaz.")
                .EmailAddress()
                .WithMessage("Geçersiz kullanıcı adı (e-posta) formatı.");

            RuleFor(x => x.Password)
                .NotEmpty()
                .WithMessage("Şifre boş olamaz.")
                .MinimumLength(6)
                .WithMessage("Şifre en az 6 karakter olmalıdır.");
        }
    }
}
