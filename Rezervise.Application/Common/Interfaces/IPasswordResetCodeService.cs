using Rezervise.Domain.Entities;

namespace Rezervise.Application.Common.Interfaces
{
    /// <summary>
    /// Şifre sıfırlama kodunun üretimi ve doğrulanması. Telefon doğrulama
    /// kodundan ayrı alanlar kullanır; ham kod yalnızca SMS gövdesinde yer alır,
    /// veritabanında SHA-256 hash'i saklanır.
    /// </summary>
    public interface IPasswordResetCodeService
    {
        /// <summary>
        /// Yeni şifre sıfırlama kodu üretir, hash'ini kullanıcıya yazar ve
        /// önceki aktif sıfırlama kodunu geçersiz kılar.
        /// </summary>
        /// <param name="user">Kodu alacak kullanıcı.</param>
        /// <param name="utcNow">İşlem zamanı (UTC).</param>
        /// <returns>SMS ile gönderilecek ham kod.</returns>
        string IssueCode(User user, DateTime utcNow);

        /// <summary>
        /// Kodu doğrular; başarısız denemede deneme sayacını artırır.
        /// Kodu tüketmez; tüketim şifre güncellemesiyle aynı atomik işlemde
        /// <see cref="MarkConsumed"/> ile yapılır.
        /// </summary>
        /// <param name="user">Doğrulanacak kullanıcı.</param>
        /// <param name="code">Kullanıcı girdisi.</param>
        /// <param name="utcNow">İşlem zamanı (UTC).</param>
        /// <returns>Başarılı mı ve başarısızsa lokalizasyon anahtarı.</returns>
        (bool Success, string? ErrorKey) VerifyCode(User user, string code, DateTime utcNow);

        /// <summary>Kodu kullanılmış olarak işaretler.</summary>
        /// <param name="user">Kullanıcı.</param>
        /// <param name="utcNow">Kullanım zamanı (UTC).</param>
        void MarkConsumed(User user, DateTime utcNow);
    }
}
