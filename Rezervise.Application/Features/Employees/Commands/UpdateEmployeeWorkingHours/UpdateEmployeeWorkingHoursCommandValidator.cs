using FluentValidation;

namespace Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours
{
    public class UpdateEmployeeWorkingHoursCommandValidator : AbstractValidator<UpdateEmployeeWorkingHoursCommand>
    {
        public UpdateEmployeeWorkingHoursCommandValidator()
        {
            RuleFor(x => x.EmployeeId)
                .NotEmpty()
                .WithMessage("Çalışan ID boş olamaz.");

            RuleFor(x => x.OwnerId)
                .NotEmpty()
                .WithMessage("Sahip ID boş olamaz.");

            RuleFor(x => x.WorkingHours)
                .NotNull()
                .WithMessage("Çalışma saatleri boş olamaz.")
                .Must(hours => hours.GroupBy(h => h.DayOfWeek).All(g => g.Count() == 1))
                .WithMessage("Aynı gün için birden fazla çalışma saati tanımlanamaz.");
        }
    }
}
