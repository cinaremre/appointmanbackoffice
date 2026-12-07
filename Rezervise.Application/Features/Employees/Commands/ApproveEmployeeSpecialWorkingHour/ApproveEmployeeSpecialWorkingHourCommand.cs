using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.ApproveEmployeeSpecialWorkingHour
{
    /// <summary>
    /// Çalışanın kendi oluşturduğu özel çalışma saatini onaylar.
    /// Yalnızca işletme yöneticisi çağırabilir.
    /// </summary>
    public class ApproveEmployeeSpecialWorkingHourCommand : IRequest<Result<Guid>>
    {
        public Guid SpecialWorkingHourId { get; set; }

        /// <summary>Yol üzerinden doğrulanacak çalışan (opsiyonel).</summary>
        public Guid? EmployeeId { get; set; }

        /// <summary>Yol üzerinden doğrulanacak işletme (opsiyonel).</summary>
        public Guid? BusinessId { get; set; }
    }
}
