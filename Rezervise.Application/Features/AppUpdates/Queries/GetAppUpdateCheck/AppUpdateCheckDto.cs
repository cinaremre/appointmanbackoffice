namespace Rezervise.Application.Features.AppUpdates.Queries.GetAppUpdateCheck
{
    /// <summary>
    /// Public update-check yanıtı. <see cref="Action"/> sunucu tarafında
    /// kurala göre hesaplanır: none / optional / force.
    /// </summary>
    public class AppUpdateCheckDto
    {
        public string Action { get; set; } = "none";
        public string Platform { get; set; } = string.Empty;
        public string CurrentVersion { get; set; } = string.Empty;
        public string MinVersion { get; set; } = string.Empty;
        public string LatestVersion { get; set; } = string.Empty;
        public string StoreUrl { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }
}
