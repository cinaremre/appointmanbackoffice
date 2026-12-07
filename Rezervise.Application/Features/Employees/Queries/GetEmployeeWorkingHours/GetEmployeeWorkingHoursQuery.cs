using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeeWorkingHours
{
    /// <summary>
    /// Çalışanın kendi çalışma saatlerini getirir. Yönetici tüm çalışanların,
    /// normal çalışan yalnızca kendi çalışma saatlerini görüntüleyebilir.
    /// </summary>
    public class GetEmployeeWorkingHoursQuery : IRequest<Result<List<EmployeeWorkingHourDto>>>
    {
        public Guid EmployeeId { get; set; }

        /// <summary>
        /// Yönetici uçlarından çağrıldığında yol üzerindeki işletme kimliği.
        /// Doluysa çalışanın bu işletmeye ait olduğu doğrulanır.
        /// </summary>
        public Guid? BusinessId { get; set; }
    }
}
