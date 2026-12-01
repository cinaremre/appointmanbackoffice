using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.CreateEmployee
{
    public class CreateEmployeeCommand : IRequest<Result<Guid>>
    {
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string? Title { get; set; }
        public string? Bio { get; set; }
        public string? ProfilePictureUrl { get; set; }
        public string PhoneNumber { get; set; }
        public string? Email { get; set; }
        public Guid BusinessId { get; set; }
        public Guid OwnerId { get; set; }
        public int DisplayOrder { get; set; } = 0;

        /// <summary>
        /// Çalışanla birlikte bir kullanıcı hesabı oluşturulsun mu? (mobilde "Hesap Oluştur").
        /// true ise <see cref="AccountEmail"/> ve <see cref="Password"/> zorunludur.
        /// </summary>
        public bool CreateAccount { get; set; }

        /// <summary>Hesap için kullanıcı adı (e-posta). Giriş bu e-posta ile yapılır.</summary>
        public string? AccountEmail { get; set; }

        /// <summary>Hesap şifresi (düz metin; sunucuda BCrypt ile hash'lenir).</summary>
        public string? Password { get; set; }

        /// <summary>
        /// Çalışana özel çalışma saatleri. Boş bırakılırsa işletmenin genel çalışma
        /// saatleri çalışanın çalışma saati olarak kopyalanır.
        /// </summary>
        public List<EmployeeWorkingHourInput>? WorkingHours { get; set; }
    }
}
