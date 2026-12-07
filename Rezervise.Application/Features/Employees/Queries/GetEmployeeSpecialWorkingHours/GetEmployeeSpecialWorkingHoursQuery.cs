using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeeSpecialWorkingHours
{
    /// <summary>
    /// Çalışanın belirli tarihlere özel çalışma saatlerini listeler.
    /// Yönetici her çalışanın, normal çalışan yalnızca kendi kayıtlarını görür.
    /// </summary>
    public class GetEmployeeSpecialWorkingHoursQuery
        : IRequest<Result<List<EmployeeSpecialWorkingHourDto>>>
    {
        public Guid EmployeeId { get; set; }

        /// <summary>
        /// Yönetici uçlarından çağrıldığında yol üzerindeki işletme kimliği.
        /// Doluysa çalışanın bu işletmeye ait olduğu doğrulanır.
        /// </summary>
        public Guid? BusinessId { get; set; }

        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }
}
