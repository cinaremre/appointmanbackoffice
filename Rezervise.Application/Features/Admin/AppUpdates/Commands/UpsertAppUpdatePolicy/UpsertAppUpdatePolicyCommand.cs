using MediatR;
using Rezervise.Application.Common.Results;

namespace Rezervise.Application.Features.Admin.AppUpdates.Commands.UpsertAppUpdatePolicy
{
    /// <summary>
    /// Backoffice: platform için sürüm kuralını oluşturur veya günceller.
    /// Platform başına tek kural tutulur; değişiklik uygulama yayını gerektirmez.
    /// </summary>
    public class UpsertAppUpdatePolicyCommand : IRequest<Result<AdminAppUpdatePolicyDto>>
    {
        public string Platform { get; set; } = string.Empty;
        public string MinVersion { get; set; } = string.Empty;
        public string LatestVersion { get; set; } = string.Empty;
        public string StoreUrl { get; set; } = string.Empty;
        public string? ForceMessage { get; set; }
        public string? OptionalMessage { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Reason { get; set; }
    }
}
