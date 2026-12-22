using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.DTOs
{
    public class BusinessDto
    {
        public DateTime? NextAvailableAt { get; set; }
        public double? DistanceKm { get; set; }
        public string? AppointmentPolicy { get; set; }
        public Guid Id { get; set; }
        public string Name { get; set; }

        /// <summary>İşletmenin benzersiz web adresi (ör. "deniz-erkek-kuaforu").</summary>
        public string Slug { get; set; } = string.Empty;

        /// <summary>Slug ve yapılandırılmış kök URL'den oluşan paylaşılabilir adres.</summary>
        public string PublicUrl { get; set; } = string.Empty;

        public string? Description { get; set; }
        public EnumBusinessType BusinessType { get; set; }
        public string Address { get; set; }
        public string PhoneNumber { get; set; }
        public string Email { get; set; }
        public string? WebsiteUrl { get; set; }
        public string? LogoUrl { get; set; }
        public bool IsActive { get; set; }
        public bool IsVerified { get; set; }

        /// <summary>Backoffice onayı: false ise işletme arama sonuçlarında görünmez.</summary>
        public bool IsApproved { get; set; }

        /// <summary>Sahibin backoffice onayı bekleyen kapatma talebi var mı.</summary>
        public bool IsClosureRequested { get; set; }

        /// <summary>Kapatma talebinin oluşturulma zamanı (UTC).</summary>
        public DateTime? ClosureRequestedAt { get; set; }

        /// <summary>Kapatma talebinde belirtilen gerekçe.</summary>
        public string? ClosureRequestReason { get; set; }

        /// <summary>İşletmenin kapatıldığı an (UTC); kapatılmamışsa null.</summary>
        public DateTime? ClosedAt { get; set; }

        public decimal? Rating { get; set; }
        public int TotalReviews { get; set; }
        public Guid OwnerId { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}