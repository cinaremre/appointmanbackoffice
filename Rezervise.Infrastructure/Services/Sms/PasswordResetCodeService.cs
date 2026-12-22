using System.Security.Cryptography;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Security;
using Rezervise.Domain.Entities;

namespace Rezervise.Infrastructure.Services.Sms
{
    /// <summary>
    /// Şifre sıfırlama kodunu üretir ve doğrular. Telefon doğrulama kodundan
    /// ayrı kullanıcı alanları kullanır; kodlar birbirinin yerine kullanılamaz.
    /// </summary>
    public sealed class PasswordResetCodeService : IPasswordResetCodeService
    {
        private readonly OtpOptions _options;

        public PasswordResetCodeService(OtpOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public string IssueCode(User user, DateTime utcNow)
        {
            ArgumentNullException.ThrowIfNull(user);

            var code = _options.HasFixedCode ? _options.FixedCode! : GenerateCode(_options.CodeLength);

            user.IssuePasswordResetCode(
                RefreshTokenHasher.Hash(code),
                utcNow.AddMinutes(_options.LifetimeMinutes),
                utcNow);

            return code;
        }

        public (bool Success, string? ErrorKey) VerifyCode(User user, string code, DateTime utcNow)
        {
            ArgumentNullException.ThrowIfNull(user);

            if (string.IsNullOrWhiteSpace(code))
                return (false, "PasswordReset.CodeRequired");

            if (string.IsNullOrWhiteSpace(user.PasswordResetCodeHash))
                return (false, "PasswordReset.InvalidCode");

            var providedHash = RefreshTokenHasher.Hash(code.Trim());
            var matches = string.Equals(user.PasswordResetCodeHash, providedHash, StringComparison.Ordinal);

            if (user.PasswordResetCodeConsumedAt.HasValue)
                return (false, matches ? "PasswordReset.CodeAlreadyUsed" : "PasswordReset.InvalidCode");

            if (user.PasswordResetCodeExpiresAt is null || user.PasswordResetCodeExpiresAt < utcNow)
                return (false, "PasswordReset.CodeExpired");

            if (user.PasswordResetAttemptCount >= _options.MaxAttempts)
                return (false, "PasswordReset.TooManyAttempts");

            if (!matches)
            {
                user.IncrementPasswordResetAttempt();
                return (false, "PasswordReset.InvalidCode");
            }

            return (true, null);
        }

        public void MarkConsumed(User user, DateTime utcNow)
        {
            ArgumentNullException.ThrowIfNull(user);
            user.MarkPasswordResetCodeConsumed(utcNow);
        }

        private static string GenerateCode(int length)
        {
            var safeLength = Math.Clamp(length, 4, 8);
            var max = (int)Math.Pow(10, safeLength);
            var value = RandomNumberGenerator.GetInt32(0, max);

            return value.ToString(new string('0', safeLength));
        }
    }
}
