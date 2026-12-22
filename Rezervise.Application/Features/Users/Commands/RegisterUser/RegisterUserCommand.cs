using Rezervise.Application.Common.Results;
using Rezervise.Domain.Enums;
using MediatR;

namespace Rezervise.Application.Features.Users.Commands.RegisterUser
{
    public class RegisterUserCommand : IRequest<Result<Guid>>
    {
        public string FirstName { get; set; }
        public string LastName { get; set; }

        /// <summary>
        /// Kullanıcı e-posta adresi. Tüm roller için opsiyoneldir: null, boş
        /// veya gönderilmemiş olabilir. Gönderildiğinde e-posta formatı ve
        /// benzersizlik kontrolü uygulanır. E-postası olmayan kullanıcılar
        /// telefon OTP doğrulaması ile giriş yapar.
        /// </summary>
        public string? Email { get; set; }
        public string PhoneNumber { get; set; }
        public string Password { get; set; }
        public EnumUserRole Role { get; set; } = EnumUserRole.Customer;
        public DateTime? DateOfBirth { get; set; }

        // Kullanıcının kayıtlı öldüğü il / ilçe.
        // Aramalarda kriter boş geldiğinde varsayılan konum olarak kullanılır.
        public int? CityId { get; set; }
        public int? DistrictId { get; set; }

        // Kullanıcının tercih ettiği dil kodu ("tr" / "en").
        // Boş gelirse varsayılan "tr" kullanılır.
        public string? LanguageCode { get; set; }

        /// <summary>
        /// Mobil cihazın FCM push token'i (opsiyonel). Gönderildiğinde kayıt
        /// sırasında bu kullanıcıya cihaz kaydı da oluşturulur; böylece ilk
        /// girişten itibaren bildirim alınabilir.
        /// </summary>
        public string? FcmToken { get; set; }

        /// <summary>Cihaz platformu (0=Android, 1=iOS). <see cref="FcmToken"/> ile birlikte gönderilmelidir.</summary>
        public Rezervise.Domain.Enums.EnumDevicePlatform? FcmPlatform { get; set; }
    }
}