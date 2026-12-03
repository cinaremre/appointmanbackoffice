using FluentValidation;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Employees.Commands.CreateTimeOff
{
    public class CreateTimeOffCommandValidator : AbstractValidator<CreateTimeOffCommand>
    {
        public CreateTimeOffCommandValidator(IDateTimeService dateTimeService)
        {
            RuleFor(x => x.EmployeeId)
                .NotEmpty()
                .WithMessage("Çalışan ID boş olamaz.");

            RuleFor(x => x.OwnerId)
                .NotEmpty()
                .WithMessage("Sahip ID boş olamaz.");

            RuleFor(x => x.StartDate)
                .NotEmpty()
                .WithMessage("Başlangıç tarihi boş olamaz.")
                .Must((command, start) =>
                {
                    var now = dateTimeService.ToBusinessLocalTime(dateTimeService.UtcNow);
                    // Tam gün izinde gün bazında, saatlik izinde an bazında geçmiş kontrolü.
                    return command.IsFullDay ? start.Date >= now.Date : start >= now;
                })
                .WithMessage("Başlangıç tarihi geçmişte olamaz.");

            RuleFor(x => x.EndDate)
                .NotEmpty()
                .WithMessage("Bitiş tarihi boş olamaz.")
                .Must((command, end) => command.IsFullDay
                    ? end.Date >= command.StartDate.Date
                    : end > command.StartDate)
                .WithMessage("Bitiş tarihi başlangıç tarihinden sonra olmalıdır.");

            RuleFor(x => x.Type)
                .IsInEnum()
                .WithMessage("Geçersiz izin türü.");

            RuleFor(x => x.Reason)
                .MaximumLength(500)
                .WithMessage("Sebep en fazla 500 karakter olmalıdır.");
        }
    }
}
