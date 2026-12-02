using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.DTOs
{
    /// <summary>
    /// Çalışanın kullanıcı hesabı durumu.
    /// </summary>
    public class EmployeeAccountDto
    {
        public Guid EmployeeId { get; set; }

        /// <summary>Çalışanın bir kullanıcı hesabına bağlı olup olmadığı.</summary>
        public bool IsLinked { get; set; }

        public Guid? UserId { get; set; }

        /// <summary>Kullanıcı adı (e-posta).</summary>
        public string? Email { get; set; }

        public string? PhoneNumber { get; set; }

        public EnumUserRole? Role { get; set; }

        public EnumAccountStatus? AccountStatus { get; set; }

        public DateTime? CreatedAt { get; set; }
    }
}
