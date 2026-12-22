using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Users.Commands.ResetPassword
{
    /// <summary>
    /// SMS ile gönderilen şifre sıfırlama koduyla yeni parola belirleme isteği.
    /// </summary>
    public class ResetPasswordCommand : IRequest<Result<bool>>
    {
        /// <summary>Kodun gönderildiği telefon numarası.</summary>
        public string PhoneNumber { get; set; } = string.Empty;

        /// <summary>
        /// Sıfırlama kodu. Başında sıfır bulunabileceği için string kabul edilir.
        /// </summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>
        /// Yeni parola. Mevcut parola politikasına uymak zorundadır.
        /// </summary>
        public string NewPassword { get; set; } = string.Empty;
    }
}
