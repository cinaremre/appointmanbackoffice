using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Services.Commands.AssignEmployeesToService
{
    /// <summary>
    /// Bir hizmete bir veya birden fazla çalışan bağlar. Var olan bağlar
    /// yeniden yazılmaz; işlem idempotenttir.
    /// </summary>
    public class AssignEmployeesToServiceCommand : IRequest<Result<List<Guid>>>
    {
        public Guid ServiceId { get; set; }
        public List<Guid> EmployeeIds { get; set; } = new();
    }
}
