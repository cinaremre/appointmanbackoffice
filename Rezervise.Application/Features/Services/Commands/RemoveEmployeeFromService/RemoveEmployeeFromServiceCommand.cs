using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Services.Commands.RemoveEmployeeFromService
{
    /// <summary>
    /// Bir hizmet ile çalışan arasındaki tek bağı kaldırır. Çalışan ve
    /// hizmet kayıtları silinmez.
    /// </summary>
    public class RemoveEmployeeFromServiceCommand : IRequest<Result<Guid>>
    {
        public Guid ServiceId { get; set; }
        public Guid EmployeeId { get; set; }
    }
}
