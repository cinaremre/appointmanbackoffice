using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.CancelTimeOff
{
    /// <summary>
    /// İzni iptal eder. Başlamadan önce çalışan kendi iznini, yönetici her izni
    /// iptal edebilir; başladıktan sonra yalnızca yönetici iptal edebilir;
    /// süresi dolmuş izne kimse dokunamaz.
    /// </summary>
    public class CancelTimeOffCommand : IRequest<Result<Guid>>
    {
        public Guid EmployeeId { get; set; }
        public Guid TimeOffId { get; set; }

        /// <summary>
        /// Yönetici uçlarından çağrıldığında yol üzerindeki işletme kimliği.
        /// Doluysa çalışanın bu işletmeye ait olduğu doğrulanır.
        /// </summary>
        public Guid? BusinessId { get; set; }

        /// <summary>JWT'den çözülen çağıran kullanıcı; gövde değerine güvenilmez.</summary>
        public Guid OwnerId { get; set; }
    }
}
