using System.Collections.Concurrent;
using Rezervise.Application.Common.Interfaces;

namespace Rezervise.Infrastructure.Services.Sms
{
    /// <summary>
    /// Telefon başına şifre sıfırlama SMS sıklığını tek süreçte tutan
    /// bellek içi sınırlayıcı. Hesap varlığından bağımsız çalışır; yatay
    /// ölçeklemede örnek başına ayrı sayaç tutulur.
    /// </summary>
    public sealed class PasswordResetRequestLimiter : IPasswordResetRequestLimiter
    {
        private readonly ConcurrentDictionary<string, DateTime> _lastRequests = new();
        private readonly object _gate = new();

        public bool TryAcquire(string phoneNumber, DateTime utcNow, TimeSpan cooldown, out int retryAfterSeconds)
        {
            retryAfterSeconds = 0;

            if (string.IsNullOrWhiteSpace(phoneNumber))
                return false;

            lock (_gate)
            {
                if (_lastRequests.TryGetValue(phoneNumber, out var last))
                {
                    var elapsed = utcNow - last;

                    if (elapsed < cooldown)
                    {
                        retryAfterSeconds = Math.Max(1, (int)Math.Ceiling((cooldown - elapsed).TotalSeconds));
                        return false;
                    }
                }

                _lastRequests[phoneNumber] = utcNow;
                return true;
            }
        }
    }
}
