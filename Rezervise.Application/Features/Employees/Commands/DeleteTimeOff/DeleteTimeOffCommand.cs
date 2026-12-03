using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.DeleteTimeOff
{
    /// <summary>
    /// Başlamamış bir izni siler. Yönetici her çalışanın, normal çalışan kendi
    /// iznini silebilir.
    /// </summary>
    public class DeleteTimeOffCommand : IRequest<Result<Guid>>
    {
        public Guid EmployeeId { get; set; }
        public Guid TimeOffId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }
    }
}
