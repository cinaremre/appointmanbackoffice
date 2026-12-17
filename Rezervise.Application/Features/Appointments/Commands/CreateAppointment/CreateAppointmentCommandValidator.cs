using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using Rezervise.Domain.ValueObjects;
using FluentValidation;

namespace Rezervise.Application.Features.Appointments.Commands.CreateAppointment
{
    /// <summary>
    /// Randevu oluşturma isteğinin doğrulaması.
    /// İki müşteri biçiminden yalnızca biri kullanılabilir:
    /// kayıtlı kullanıcı (<c>userId</c>) veya misafir (<c>guestFirstName</c> +
    /// <c>guestLastName</c>). İkisi birlikte gönderilirse alan bazlı 400 döner.
    /// </summary>
    public class CreateAppointmentCommandValidator : AbstractValidator<CreateAppointmentCommand>
    {
        private readonly IDateTimeService _dateTimeService;

        public CreateAppointmentCommandValidator(IDateTimeService dateTimeService)
        {
            _dateTimeService = dateTimeService;

            RuleFor(x => x.GroupSize).InclusiveBetween(1,1000).WithMessage("Kişi sayısı 1–1000 arasında olmalıdır.");
            RuleFor(x => x.BusinessId)
                .NotEmpty()
                .WithMessage("İşletme ID boş olamaz.");

            RuleFor(x => x.ServiceId)
                .NotEmpty()
                .WithMessage("Hizmet ID boş olamaz.");

            RuleFor(x => x.EmployeeId)
                .NotEmpty()
                .WithMessage("Çalışan ID boş olamaz.");

            RuleFor(x => x.AppointmentDate)
                .NotEmpty()
                .WithMessage("Randevu tarihi boş olamaz.");

            RuleFor(x => x.AppointmentDate)
                .Must(BeInFuture)
                .WithMessage("Randevu tarihi geçmiş olamaz.");

            RuleFor(x => x.AppointmentDate)
                .Must(BeValidLocalHour)
                .WithMessage("Randevu saati 06:00-23:59 arasında olmalıdır.");

            RuleFor(x => x.AppointmentDate)
                .Must(BeMultipleOfFiveLocalMinutes)
                .WithMessage("Randevu saati 5 dakikanın katı olmalıdır.");

            RuleFor(x => x.Notes)
                .MaximumLength(500)
                .WithMessage("Notlar 500 karakterden uzun olamaz.");

            // Misafir müşteri: kullanıcı kimliği yokken ad ve soyad zorunlu.
            RuleFor(x => x.GuestFirstName)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .WithMessage("Misafir adı boş olamaz.")
                .Must(HasValidGuestNameLength)
                .WithMessage("Misafir adı 2-50 karakter arasında olmalıdır.")
                .When(x => !HasUserId(x));

            RuleFor(x => x.GuestLastName)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .WithMessage("Misafir soyadı boş olamaz.")
                .Must(HasValidGuestNameLength)
                .WithMessage("Misafir soyadı 2-50 karakter arasında olmalıdır.")
                .When(x => !HasUserId(x));

            // İletişim kopmasın diye misafir randevuda telefon zorunlu.
            RuleFor(x => x.GuestPhoneNumber)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .WithMessage("Misafir telefon numarası boş olamaz.")
                .Must(BeValidPhoneNumber)
                .WithMessage("Geçersiz telefon numarası formatı.")
                .When(x => !HasUserId(x));

            // Kullanıcı kimliği varken misafir alanları gönderilemez.
            RuleFor(x => x.GuestFirstName)
                .Empty()
                .When(x => HasUserId(x) && !string.IsNullOrWhiteSpace(x.GuestFirstName))
                .WithMessage("Kullanıcı ID ile misafir adı birlikte gönderilemez.");

            RuleFor(x => x.GuestLastName)
                .Empty()
                .When(x => HasUserId(x) && !string.IsNullOrWhiteSpace(x.GuestLastName))
                .WithMessage("Kullanıcı ID ile misafir soyadı birlikte gönderilemez.");

            RuleFor(x => x.GuestPhoneNumber)
                .Empty()
                .When(x => HasUserId(x) && !string.IsNullOrWhiteSpace(x.GuestPhoneNumber))
                .WithMessage("Kullanıcı ID ile misafir telefonu birlikte gönderilemez.");
        }

        // Guid.Empty "gönderilmedi" olarak kabul edilir.
        private static bool HasUserId(CreateAppointmentCommand command)
            => command.UserId.HasValue && command.UserId.Value != Guid.Empty;

        private static bool HasValidGuestNameLength(string? value)
        {
            var trimmed = value?.Trim();
            return trimmed is { Length: >= 2 and <= 50 };
        }

        private static bool BeValidPhoneNumber(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            try
            {
                _ = new PhoneNumber(value);
                return true;
            }
            catch (DomainException)
            {
                return false;
            }
        }

        // İstek tarihi UTC anıdır; mesai saatleri ise işletmenin yerel duvar saatidir.
        private bool BeInFuture(DateTime date) => date > _dateTimeService.UtcNow;

        private bool BeValidLocalHour(DateTime date)
        {
            var local = _dateTimeService.ToBusinessLocalTime(date);
            return local.Hour >= 6 && local.Hour <= 23;
        }

        private bool BeMultipleOfFiveLocalMinutes(DateTime date)
        {
            var local = _dateTimeService.ToBusinessLocalTime(date);
            return local.Minute % 5 == 0;
        }
    }
}
