using FluentValidation;

namespace Rezervise.Application.Features.Businesses.Commands.CancelClosureRequest
{
    public class CancelClosureRequestCommandValidator : AbstractValidator<CancelClosureRequestCommand>
    {
        public CancelClosureRequestCommandValidator()
        {
            RuleFor(x => x.BusinessId)
                .NotEmpty()
                .WithMessage("İşletme ID boş olamaz.");

            RuleFor(x => x.OwnerId)
                .NotEmpty()
                .WithMessage("Sahip ID boş olamaz.");
        }
    }
}
