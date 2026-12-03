using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Enums;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetTimeOffs
{
    /// <summary>
    /// Bir çalışanın izinlerini listeler. İşletme yöneticisi her çalışanın,
    /// normal çalışan yalnızca kendi izinlerini görebilir. Tarih aralığı
    /// filtresi yerel takvim günleriyle çalışır (bitiş dahil).
    /// </summary>
    public class GetTimeOffsQuery : IRequest<Result<List<EmployeeTimeOffDto>>>
    {
        public Guid EmployeeId { get; set; }

        /// <summary>Filtre başlangıcı (yerel tarih); boş ise sınırsız.</summary>
        public DateTime? StartDate { get; set; }

        /// <summary>Filtre bitişi (yerel tarih, dahil); boş ise sınırsız.</summary>
        public DateTime? EndDate { get; set; }

        /// <summary>Durum filtresi; boş ise tüm durumlar.</summary>
        public EnumTimeOffStatus? Status { get; set; }
    }
}
