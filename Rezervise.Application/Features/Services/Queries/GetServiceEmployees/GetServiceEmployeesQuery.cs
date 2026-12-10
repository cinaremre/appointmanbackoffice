using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Services.Queries.GetServiceEmployees
{
    /// <summary>
    /// Bir hizmete bağlı çalışanları döndürür. Yalnızca işletme yöneticisi
    /// tarafından kullanılan yönetim sorgusudur.
    /// </summary>
    public class GetServiceEmployeesQuery : IRequest<Result<List<EmployeeDto>>>
    {
        public Guid ServiceId { get; set; }
    }
}
