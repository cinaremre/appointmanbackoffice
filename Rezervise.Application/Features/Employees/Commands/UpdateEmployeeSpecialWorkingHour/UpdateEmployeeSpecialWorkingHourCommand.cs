using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.UpdateEmployeeSpecialWorkingHour
{
    /// <summary>
    /// Tarihe özel çalışma saatini günceller. Yalnızca işletme yöneticisi.
    /// </summary>
    public class UpdateEmployeeSpecialWorkingHourCommand : IRequest<Result<Guid>>
    {
        public Guid EmployeeId { get; set; }
        public Guid SpecialWorkingHourId { get; set; }

        /// <summary>
        /// Yönetici uçlarından çağrıldığında yol üzerindeki işletme kimliği.
        /// Doluysa çalışanın bu işletmeye ait olduğu doğrulanır.
        /// </summary>
        public Guid? BusinessId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }

        public DateTime Date { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public bool IsClosed { get; set; }

        /// <summary>Özel gün molası başlangıcı (opsiyonel).</summary>
        public TimeSpan? BreakStartTime { get; set; }

        /// <summary>Özel gün molası bitişi (opsiyonel).</summary>
        public TimeSpan? BreakEndTime { get; set; }
    }
}
