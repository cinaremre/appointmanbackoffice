namespace Rezervise.Application.Features.Admin.AppUpdates
{
    /// <summary>Backoffice mobil uygulama sürüm kuralı görünümü.</summary>
    public class AdminAppUpdatePolicyDto
    {
        public Guid Id { get; set; }
        public string Platform { get; set; } = string.Empty;
        public string MinVersion { get; set; } = string.Empty;
        public string LatestVersion { get; set; } = string.Empty;
        public string StoreUrl { get; set; } = string.Empty;
        public string ForceMessage { get; set; } = string.Empty;
        public string OptionalMessage { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
