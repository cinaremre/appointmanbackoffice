using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.RejectEmployeeSpecialWorkingHour
{
    /// <summary>
    /// Çalışanın kendi oluşturduğu özel çalışma saatini reddeder (soft delete).
    /// Yalnızca işletme yöneticisi çağırabilir.
    /// </summary>
    public class RejectEmployeeSpecialWorkingHourCommand : IRequest<Result<Guid>>
    {
        public Guid SpecialWorkingHourId { get; set; }

        public Guid? EmployeeId { get; set; }

        public Guid? BusinessId { get; set; }

        public string? Reason { get; set; }
    }
}
