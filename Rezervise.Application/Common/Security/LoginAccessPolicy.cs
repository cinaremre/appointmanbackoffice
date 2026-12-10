using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.Security
{
    /// <summary>
    /// Tek giriş kapısı politikası. Mobil API ve backoffice aynı hesap hakkında
    /// aynı kararı vermelidir: idari kilit (Locked), pasif hesap (Inactive) ve
    /// art arda başarısız denemeden doğan süreli kilit aynı kurallarla uygulanır.
    /// </summary>
    public static class LoginAccessPolicy
    {
        /// <summary>Hesap kilitli olduğunda istemciye dönen sabit hata anahtarı.</summary>
        public const string AccountLockedError = "Auth.AccountLocked";

        /// <summary>Hesap pasif/aktif olmadığında istemciye dönen sabit hata anahtarı.</summary>
        public const string AccountDisabledError = "Auth.AccountDisabled";

        /// <summary>
        /// Parola doğrulanmadan önce hesabın giriş yapabilir durumda olup olmadığını
        /// değerlendirir. Böylece kilitli/pasif hesaplar için parola denemesi bile
        /// yapılmaz ve iki host aynı cevabı üretir.
        /// </summary>
        /// <param name="user">Kimliği çözülmüş kullanıcı.</param>
        /// <returns>İzin verildi mi, değilse sabit hata anahtarı ve metrik sonucu.</returns>
        public static LoginAccessDecision Evaluate(User user)
        {
            ArgumentNullException.ThrowIfNull(user);

            // İdari kilit: hesap durumu doğrudan Locked yapılmış.
            if (user.AccountStatus == EnumAccountStatus.Locked)
                return LoginAccessDecision.Deny(AccountLockedError, "locked");

            // Pasif, doğrulama bekleyen veya silinmiş hesaplar giriş yapamaz.
            if (user.AccountStatus != EnumAccountStatus.Active)
                return LoginAccessDecision.Deny(AccountDisabledError, "account_disabled");

            // Süreli kilit: art arda başarısız denemelerden doğan geçici kilit.
            if (user.IsLockedOut)
                return LoginAccessDecision.Deny(AccountLockedError, "locked");

            return LoginAccessDecision.Allow();
        }

        /// <summary>Başarısız parola denemesini ortak eşik ve süre ile kaydeder.</summary>
        /// <param name="user">Parolası doğrulanamayan kullanıcı.</param>
        public static void RegisterFailedAttempt(User user)
        {
            ArgumentNullException.ThrowIfNull(user);

            user.RegisterFailedLogin(
                AccountLockoutPolicy.MaxFailedAccessAttempts,
                AccountLockoutPolicy.LockoutDuration);
        }

        /// <summary>Başarılı girişte sayaç ve süreli kilidi temizler.</summary>
        /// <param name="user">Giriş yapan kullanıcı.</param>
        public static void RegisterSuccessfulLogin(User user)
        {
            ArgumentNullException.ThrowIfNull(user);

            user.RegisterSuccessfulLogin();
        }
    }

    /// <summary>
    /// <see cref="LoginAccessPolicy.Evaluate"/> sonucu. Hata anahtarı bilinçli olarak
    /// sabittir; iki host da aynı istemci sözleşmesini döndürür.
    /// </summary>
    /// <param name="IsAllowed">Giriş akışına devam edilebilir mi.</param>
    /// <param name="ErrorCode">Reddedildiyse sabit hata anahtarı.</param>
    /// <param name="MetricOutcome">Metrik etiketi (success hariç).</param>
    public readonly record struct LoginAccessDecision(
        bool IsAllowed,
        string? ErrorCode,
        string? MetricOutcome)
    {
        /// <summary>Girişe izin verilen karar.</summary>
        public static LoginAccessDecision Allow() => new(true, null, null);

        /// <summary>Girişi reddeden karar.</summary>
        public static LoginAccessDecision Deny(string errorCode, string metricOutcome)
            => new(false, errorCode, metricOutcome);
    }
}
