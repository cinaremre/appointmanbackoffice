using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeeServices
{
    /// <summary>
    /// Çalışanın verebildiği hizmetleri döndürür.
    /// </summary>
    public class GetEmployeeServicesQuery : IRequest<Result<List<ServiceDto>>>
    {
        public Guid EmployeeId { get; set; }
    }
}
