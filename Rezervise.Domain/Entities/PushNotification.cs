using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Push bildirimi için kalıcı kuyruk kaydı (transactional outbox).
    /// Kayıt veritabanına yazıldığı anda bildirim uygulama yeniden başlasa da
    /// kaybolmaz; arka plan servisi bekleyen kayıtları sırayla gönderir.
    /// </summary>
    public class PushNotification : BaseEntity
    {
        /// <summary>Bekliyor: ilk gönderim denemesi yapılmadı.</summary>
        public const string StatusPending = "Pending";

        /// <summary>Geçici hata: NextAttemptAtUtc zamanında yeniden denenecek.</summary>
        public const string StatusRetry = "Retry";

        /// <summary>FCM tarafından kabul edildi.</summary>
        public const string StatusSent = "Sent";

        /// <summary>Tüm denemeler tükendi (dead-letter).</summary>
        public const string StatusFailed = "Failed";

        /// <summary>FCM token'i geçersiz; cihaz kaydı pasifleştirildi.</summary>
        public const string StatusInvalidToken = "InvalidToken";

        public const int MaxTitleLength = 200;
        public const int MaxBodyLength = 1000;
        public const int MaxTokenLength = 512;
        public const int MaxDataLength = 2000;

        public Guid UserId { get; private set; }

        /// <summary>Hedef FCM cihaz token'i (gönderim anındaki değer).</summary>
        public string Token { get; private set; } = string.Empty;

        public string Title { get; private set; } = string.Empty;
        public string Body { get; private set; } = string.Empty;

        /// <summary>Ek veriler (JSON, key/value). Yoksa null.</summary>
        public string? DataJson { get; private set; }

        public string Status { get; private set; } = StatusPending;

        /// <summary>Yapılan gönderim denemesi sayısı.</summary>
        public int Attempts { get; private set; }

        public DateTime NextAttemptAtUtc { get; private set; }

        /// <summary>
        /// Bir worker'ın kaydı işlediğini gösteren kira süresi. Worker çökerse
        /// süre dolduktan sonra kayıt yeniden alınır.
        /// </summary>
        public DateTime? LockedUntilUtc { get; private set; }

        public string? LastError { get; private set; }
        public string? ProviderMessageId { get; private set; }
        public DateTime? SentAtUtc { get; private set; }

        private PushNotification() { }

        public PushNotification(
            Guid userId,
            string token,
            string title,
            string body,
            string? dataJson,
            DateTime nowUtc)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("Kullanıcı ID boş olamaz.", nameof(userId));

            if (string.IsNullOrWhiteSpace(token))
                throw new DomainException("PushNotification.TokenRequired");

            if (string.IsNullOrWhiteSpace(title))
                throw new DomainException("PushNotification.TitleRequired");

            UserId = userId;
            Token = Truncate(token.Trim(), MaxTokenLength);
            Title = Truncate(title.Trim(), MaxTitleLength);
            Body = Truncate((body ?? string.Empty).Trim(), MaxBodyLength);
            DataJson = dataJson is null ? null : Truncate(dataJson, MaxDataLength);
            Status = StatusPending;
            NextAttemptAtUtc = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        }

        /// <summary>Kaydı kira altına alır; süre boyunca başka worker almaz.</summary>
        public void Lock(DateTime nowUtc, TimeSpan lease)
        {
            LockedUntilUtc = nowUtc.Add(lease);
        }

        public void MarkSent(string? providerMessageId, DateTime nowUtc)
        {
            Attempts++;
            Status = StatusSent;
            ProviderMessageId = string.IsNullOrWhiteSpace(providerMessageId)
                ? null
                : Truncate(providerMessageId, 200);
            SentAtUtc = nowUtc;
            LastError = null;
            LockedUntilUtc = null;
            UpdatedAt = nowUtc;
        }

        public void MarkInvalidToken(string? error, DateTime nowUtc)
        {
            Attempts++;
            Status = StatusInvalidToken;
            LastError = Truncate(error ?? "UNREGISTERED", 1000);
            LockedUntilUtc = null;
            UpdatedAt = nowUtc;
        }

        public void ScheduleRetry(string? error, DateTime nextAttemptAtUtc, DateTime nowUtc)
        {
            Attempts++;
            Status = StatusRetry;
            LastError = Truncate(error ?? string.Empty, 1000);
            NextAttemptAtUtc = nextAttemptAtUtc;
            LockedUntilUtc = null;
            UpdatedAt = nowUtc;
        }

        public void MarkFailed(string? error, DateTime nowUtc)
        {
            Attempts++;
            Status = StatusFailed;
            LastError = Truncate(error ?? string.Empty, 1000);
            LockedUntilUtc = null;
            UpdatedAt = nowUtc;
        }

        private static string Truncate(string value, int maxLength)
            => value.Length <= maxLength ? value : value[..maxLength];
    }
}
