using Rezervise.Application.Common.Results;
using Rezervise.Domain.Enums;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.CreateTimeOff
{
    /// <summary>
    /// Çalışana izin ekler. İşletme yöneticisi her çalışana, normal çalışan
    /// yalnızca kendisine izin ekleyebilir.
    /// </summary>
    public class CreateTimeOffCommand : IRequest<Result<Guid>>
    {
        public Guid EmployeeId { get; set; }

        /// <summary>
        /// Yönetici uçlarından çağrıldığında yol üzerindeki işletme kimliği.
        /// Doluysa çalışanın bu işletmeye ait olduğu doğrulanır.
        /// </summary>
        public Guid? BusinessId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        /// <summary>Tam gün izin mi (true) yoksa saatlik izin mi (false).</summary>
        public bool IsFullDay { get; set; }

        public EnumTimeOffType Type { get; set; }
        public string? Reason { get; set; }
    }
}
