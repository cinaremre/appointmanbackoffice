namespace Rezervise.Application.Common.Interfaces
{
    /// <summary>
    /// Telefon başına SMS gönderim sıklığını sınırlar. Hesabın var olup
    /// olmadığından bağımsız çalışır; böylece limit yanıtı hesap varlığını
    /// sızdırmaz.
    /// </summary>
    public interface IPasswordResetRequestLimiter
    {
        /// <summary>
        /// Numara için gönderim hakkı talep eder. Bekleme süresi dolmadıysa
        /// izin vermez ve kalan saniyeyi döndürür.
        /// </summary>
        /// <param name="phoneNumber">Kanonik telefon numarası.</param>
        /// <param name="utcNow">İşlem zamanı (UTC).</param>
        /// <param name="cooldown">İki gönderim arasındaki asgari süre.</param>
        /// <param name="retryAfterSeconds">Reddedildiğinde kalan süre (saniye).</param>
        /// <returns>Gönderim yapılabilirse true.</returns>
        bool TryAcquire(string phoneNumber, DateTime utcNow, TimeSpan cooldown, out int retryAfterSeconds);
    }
}
