using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetEmployeeAccount
{
    /// <summary>
    /// Çalışanın kullanıcı hesabı durumunu getirir.
    /// </summary>
    public class GetEmployeeAccountQuery : IRequest<Result<EmployeeAccountDto>>
    {
        public Guid EmployeeId { get; set; }
    }
}
