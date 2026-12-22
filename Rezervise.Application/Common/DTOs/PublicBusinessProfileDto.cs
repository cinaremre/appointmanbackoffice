using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.DTOs
{
    /// <summary>
    /// Slug üzerinden anonim olarak dönen herkese açık işletme profili.
    /// Yalnızca public işletme bilgilerini içerir; sahiplik, kapanış/onay
    /// durumu, finans ve müşteri verileri bu modele dahil edilmez.
    /// </summary>
    public class PublicBusinessProfileDto
    {
        public Guid Id { get; set; }
        public string BusinessName { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string PublicUrl { get; set; } = string.Empty;
        public string? Description { get; set; }
        public EnumBusinessType BusinessType { get; set; }
        public string Address { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? WebsiteUrl { get; set; }
        public string? LogoUrl { get; set; }
        public decimal? Rating { get; set; }
        public int TotalReviews { get; set; }
        public List<PublicBusinessServiceDto> Services { get; set; } = new();
    }

    /// <summary>Public işletme profilinde listelenen aktif hizmet özeti.</summary>
    public class PublicBusinessServiceDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal? Price { get; set; }
        public int DurationMinutes { get; set; }
    }
}
