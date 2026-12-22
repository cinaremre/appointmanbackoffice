using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Users.Commands.ForgotPassword
{
    /// <summary>
    /// SMS tabanlı şifre sıfırlama kodu gönderme isteği. Numaranın kayıtlı
    /// olup olmadığı yanıt üzerinden anlaşılamaz.
    /// </summary>
    public class ForgotPasswordCommand : IRequest<Result<bool>>
    {
        /// <summary>
        /// Kodun gönderileceği telefon numarası. "0555 111 22 33" ve
        /// "+90 555 111 22 33" gibi yazımlar kanonik biçime normalize edilir.
        /// </summary>
        public string PhoneNumber { get; set; } = string.Empty;
    }
}
