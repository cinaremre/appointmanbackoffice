using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.UpdateEmployeeAccount
{
    /// <summary>
    /// Çalışanın mevcut kullanıcı hesabının bilgilerini (kullanıcı adı ve/veya
    /// şifre) günceller. Yalnızca işletme yöneticisi yapabilir.
    /// </summary>
    public class UpdateEmployeeAccountCommand : IRequest<Result<Guid>>
    {
        public Guid EmployeeId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }

        /// <summary>Yeni kullanıcı adı (e-posta); gönderilmezse değişmez.</summary>
        public string? Email { get; set; }

        /// <summary>Yeni şifre; gönderilmezse değişmez.</summary>
        public string? Password { get; set; }
    }
}
