using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.DeactivateEmployee
{
    public class DeactivateEmployeeCommand : IRequest<Result<EmployeeDeactivationResultDto>>
    {
        public Guid EmployeeId { get; set; }
        public Guid BusinessId { get; set; }
        public Guid OwnerId { get; set; }
        public string? Reason { get; set; }
    }
}