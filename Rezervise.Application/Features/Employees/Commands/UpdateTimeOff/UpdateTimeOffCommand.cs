using Rezervise.Application.Common.Results;
using Rezervise.Domain.Enums;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.UpdateTimeOff
{
    /// <summary>
    /// Mevcut izni düzenler. Yalnızca başlamamış ve onay bekleyen izinler
    /// düzenlenebilir.
    /// </summary>
    public class UpdateTimeOffCommand : IRequest<Result<Guid>>
    {
        public Guid EmployeeId { get; set; }
        public Guid TimeOffId { get; set; }

        /// <summary>
        /// Yönetici uçlarından çağrıldığında yol üzerindeki işletme kimliği.
        /// Doluysa çalışanın bu işletmeye ait olduğu doğrulanır.
        /// </summary>
        public Guid? BusinessId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsFullDay { get; set; }
        public EnumTimeOffType Type { get; set; }
        public string? Reason { get; set; }
    }
}
