using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.LinkEmployeeAccount
{
    /// <summary>
    /// Daha önce hesapsız oluşturulmuş bir çalışana sonradan kullanıcı hesabı
    /// (kullanıcı adı + şifre) ekler.
    /// </summary>
    public class LinkEmployeeAccountCommand : IRequest<Result<Guid>>
    {
        public Guid EmployeeId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }

        /// <summary>Kullanıcı adı (e-posta); girişte kullanılır.</summary>
        public string Email { get; set; }

        /// <summary>Şifre (düz metin; sunucuda BCrypt ile hash'lenir).</summary>
        public string Password { get; set; }
    }
}
