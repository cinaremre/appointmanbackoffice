using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetTimeOffById
{
    /// <summary>
    /// Tek bir izin kaydını getirir. Yönetici her çalışanın, normal çalışan
    /// yalnızca kendi iznini görüntüleyebilir.
    /// </summary>
    public class GetTimeOffByIdQuery : IRequest<Result<EmployeeTimeOffDto>>
    {
        public Guid EmployeeId { get; set; }
        public Guid TimeOffId { get; set; }
    }
}
