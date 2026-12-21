namespace Rezervise.Application.Features.AppUpdates.Queries.GetAppUpdateCheck
{
    /// <summary>
    /// Anonim mobil uygulama güncelleme kontrolü isteği.
    /// </summary>
    public class GetAppUpdateCheckQuery : MediatR.IRequest<Common.Results.Result<AppUpdateCheckDto>>
    {
        /// <summary>İşletim sistemi platformu: "ios" veya "android".</summary>
        public string Platform { get; set; } = string.Empty;

        /// <summary>Uygulamanın mevcut sürümü ("x.y.z").</summary>
        public string Version { get; set; } = string.Empty;
    }
}
