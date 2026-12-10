using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.UpdateEmployeeServices
{
    /// <summary>
    /// Yalnızca hedef çalışanın hizmet bağlarını verilen listeyle eşitler.
    /// Listede olmayan bağlar kaldırılır, eksik olanlar eklenir; diğer
    /// çalışanların bağlarına dokunulmaz.
    /// </summary>
    public class UpdateEmployeeServicesCommand : IRequest<Result<List<Guid>>>
    {
        public Guid EmployeeId { get; set; }
        public List<Guid> ServiceIds { get; set; } = new();
    }
}
