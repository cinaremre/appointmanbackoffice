using Rezervise.Application.Common.Results;
using MediatR;

namespace Rezervise.Application.Features.Owner.Businesses.Queries.GetMyBusinessDetail
{
    /// <summary>
    /// İşletme sahibinin kendi işletmesinin detayı. Sahiplik handler'da
    /// doğrulanır; başkasının işletmesi FORBIDDEN döner.
    /// </summary>
    public class GetMyBusinessDetailQuery : IRequest<Result<OwnerBusinessDetailDto>>
    {
        public Guid BusinessId { get; set; }
    }

    /// <summary>İşletme detayı + operasyonel sayılar.</summary>
    public class OwnerBusinessDetailDto
    {
        public Guid Id { get; init; }

        public string Name { get; init; } = string.Empty;

        /// <summary>İşletmenin benzersiz web adresi.</summary>
        public string Slug { get; init; } = string.Empty;

        /// <summary>Paylaşılabilir tam public adres (slug + yapılandırılmış kök URL).</summary>
        public string PublicUrl { get; init; } = string.Empty;

        public string? Description { get; init; }

        /// <summary>Randevular arasında bırakılan tampon süre (dakika).</summary>
        public int AppointmentBufferMinutes { get; init; }

        public bool IsActive { get; init; }

        public bool IsVerified { get; init; }

        public decimal? Rating { get; init; }

        public int TotalReviews { get; init; }

        public int CityId { get; init; }

        /// <summary>Şehir adı (orn. "İstanbul"); şehir bulunamazsa boş.</summary>
        public string CityName { get; init; } = string.Empty;

        public string Address { get; init; } = string.Empty;

        public string PhoneNumber { get; init; } = string.Empty;

        public string Email { get; init; } = string.Empty;

        public DateTime CreatedAt { get; init; }

        /// <summary>Aktif (satışta) hizmet sayısı.</summary>
        public int ActiveServiceCount { get; init; }

        /// <summary>Silinmemiş çalışan sayısı.</summary>
        public int EmployeeCount { get; init; }

        /// <summary>Bugünün (UTC) randevu sayısı.</summary>
        public int TodayAppointmentCount { get; init; }
    }
}
