using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.RemoveEmployeeAccount
{
    /// <summary>
    /// Çalışanın kullanıcı hesabı bağlantısını kaldırır ve hesabı devre dışı
    /// bırakır. Çalışan kaydı silinmez.
    /// </summary>
    public class RemoveEmployeeAccountCommand : IRequest<Result<Guid>>
    {
        public Guid EmployeeId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }
    }
}
