using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.DeleteEmployeeSpecialWorkingHour
{
    /// <summary>
    /// Tarihe özel çalışma saatini siler. Yalnızca işletme yöneticisi.
    /// </summary>
    public class DeleteEmployeeSpecialWorkingHourCommand : IRequest<Result<Guid>>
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
    }
}
