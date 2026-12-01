using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.UpdateEmployeeWorkingHours
{
    /// <summary>
    /// Çalışanın çalışma saatlerini topluca değiştirir (mevcut saatler silinir,
    /// gönderilen saatler yeniden yazılır). Yalnızca işletme yöneticisi yapabilir.
    /// </summary>
    public class UpdateEmployeeWorkingHoursCommand : IRequest<Result<Guid>>
    {
        public Guid EmployeeId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }

        public List<EmployeeWorkingHourInput> WorkingHours { get; set; } = new();
    }
}
