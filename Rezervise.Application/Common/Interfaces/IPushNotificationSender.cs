using Rezervise.Application.Common.Models;

namespace Rezervise.Application.Common.Interfaces
{
    /// <summary>
    /// Tek bir push bildiriminin gönderim sonucu.
    /// </summary>
    public record PushSendResult
    {
        /// <summary>Gönderim FCM tarafından kabul edildi mi?</summary>
        public bool Success { get; init; }

        /// <summary>FCM token'i geçersiz/ilişkisi kaldırılmış bildirir (UNREGISTERED).</summary>
        public bool InvalidToken { get; init; }

        /// <summary>FCM'nin döndürdüğü mesaj kimliği (başarıda).</summary>
        public string? ProviderMessageId { get; init; }

        /// <summary>Başarısızlıkta sağlayıcı mesajı (log için).</summary>
        public string? Error { get; init; }

        public static PushSendResult Accepted(string? providerMessageId) =>
            new() { Success = true, ProviderMessageId = providerMessageId };

        public static PushSendResult Unregistered => new() { Success = false, InvalidToken = true };

        public static PushSendResult Failed(string error) =>
            new() { Success = false, Error = error };
    }

    /// <summary>
    /// Push bildirimi taşıması soyutlaması (SMS/e-posta deseni ile aynı):
    /// somut sağlayıcı FCM'dir; yapılandırma yoksa log taşıması kullanılır.
    /// </summary>
    public interface IPushNotificationSender
    {
        /// <summary>Tek cihaza bildirim gönderir; taşıma hatası istisna DEGIL, sonuç döner.</summary>
        /// <param name="message">Gönderilecek bildirim.</param>
        /// <param name="cancellationToken">İptal token'i.</param>
        /// <returns>Gönderim sonucu.</returns>
        Task<PushSendResult> SendAsync(PushMessage message, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Push bildirimlerini kalıcı kuyruğa (veritabanı) yazar. Çağıran, kayıt
    /// tamamlandığında bildirimin kuyruğa alındığından emin olur; gönderim
    /// arka planda <see cref="IPushDispatcher"/> tarafından yapılır.
    /// </summary>
    public interface IPushQueue
    {
        /// <summary>Bildirimi kalıcı kuyruğa yazar.</summary>
        /// <param name="message">Kuyruğa alınacak bildirim.</param>
        /// <param name="cancellationToken">İptal token'i.</param>
        /// <returns>Kayıt yazıldıysa true; geçersiz girdide false.</returns>
        Task<bool> EnqueueAsync(PushMessage message, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Kuyruktaki bekleyen bildirimleri gönderir. Arka plan servisi periyodik
    /// olarak çağırır; her çağrı en fazla <paramref name="batchSize"/> kayıt işler.
    /// </summary>
    public interface IPushDispatcher
    {
        /// <summary>Zamanı gelmiş bildirimleri kiralar, gönderir ve sonucu yazar.</summary>
        /// <param name="batchSize">Tek çağrıda işlenecek en fazla kayıt.</param>
        /// <param name="cancellationToken">İptal token'i.</param>
        /// <returns>Bu çağrıda işlenen kayıt sayısı.</returns>
        Task<int> DispatchDueAsync(int batchSize, CancellationToken cancellationToken = default);
    }
}
