using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using System.Text.Json;

namespace Rezervise.Application.Common.Services
{
    /// <summary>
    /// Kalıcı push kuyruğunu boşaltır. Her kayıt önce kiralanır (lease), sonra
    /// gönderilir; sonuç kalıcı olarak yazılır.
    /// <list type="bullet">
    /// <item>Başarı: <c>Sent</c>.</item>
    /// <item>FCM UNREGISTERED: <c>InvalidToken</c>, cihaz kaydı pasifleştirilir.</item>
    /// <item>Geçici hata: <c>Retry</c>, artan bekleme ile; <see cref="MaxAttempts"/> sonunda <c>Failed</c> (dead-letter).</item>
    /// </list>
    /// Worker çökerse kira süresi dolunca kayıt yeniden alınır (en az bir kez teslim).
    /// </summary>
    public sealed class PushDispatcher : IPushDispatcher
    {
        public const int MaxAttempts = 3;

        private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan RetryStep = TimeSpan.FromSeconds(30);

        private readonly IRepository<PushNotification> _outbox;
        private readonly IRepository<DeviceToken> _deviceTokens;
        private readonly IPushNotificationSender _sender;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeService _clock;

        public PushDispatcher(
            IRepository<PushNotification> outbox,
            IRepository<DeviceToken> deviceTokens,
            IPushNotificationSender sender,
            IUnitOfWork unitOfWork,
            IDateTimeService clock)
        {
            _outbox = outbox;
            _deviceTokens = deviceTokens;
            _sender = sender;
            _unitOfWork = unitOfWork;
            _clock = clock;
        }

        public async Task<int> DispatchDueAsync(int batchSize, CancellationToken cancellationToken = default)
        {
            if (batchSize <= 0)
                return 0;

            var now = _clock.UtcNow;

            var due = (await _outbox.FindAsync(
                    n => !n.IsDeleted
                         && (n.Status == PushNotification.StatusPending || n.Status == PushNotification.StatusRetry)
                         && n.NextAttemptAtUtc <= now
                         && (n.LockedUntilUtc == null || n.LockedUntilUtc <= now),
                    cancellationToken))
                .OrderBy(n => n.NextAttemptAtUtc)
                .Take(batchSize)
                .ToList();

            if (due.Count == 0)
                return 0;

            foreach (var entry in due)
                entry.Lock(now, Lease);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            foreach (var entry in due)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await ProcessAsync(entry, cancellationToken);
            }

            return due.Count;
        }

        private async Task ProcessAsync(PushNotification entry, CancellationToken cancellationToken)
        {
            var message = new PushMessage
            {
                UserId = entry.UserId,
                Token = entry.Token,
                Title = entry.Title,
                Body = entry.Body,
                Data = DeserializeData(entry.DataJson)
            };

            var result = await _sender.SendAsync(message, cancellationToken);
            var now = _clock.UtcNow;

            if (result.Success)
            {
                entry.MarkSent(result.ProviderMessageId, now);
            }
            else if (result.InvalidToken)
            {
                entry.MarkInvalidToken(result.Error, now);
                await DeactivateDeviceAsync(entry, cancellationToken);
            }
            else if (entry.Attempts + 1 < MaxAttempts)
            {
                var backoff = TimeSpan.FromTicks(RetryStep.Ticks * (entry.Attempts + 1));
                entry.ScheduleRetry(result.Error, now.Add(backoff), now);
            }
            else
            {
                entry.MarkFailed(result.Error, now);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        /// <summary>
        /// FCM'nin geçersiz bildirdiği token'i pasifleştirir. Temizlik hatası
        /// bildirim sonucunu değiştirmez; kayıt zaten InvalidToken olarak işaretlidir.
        /// </summary>
        private async Task DeactivateDeviceAsync(PushNotification entry, CancellationToken cancellationToken)
        {
            var devices = await _deviceTokens.FindAsync(
                d => d.UserId == entry.UserId && d.Token == entry.Token && !d.IsDeleted,
                cancellationToken);

            foreach (var device in devices)
                device.Deactivate();
        }

        private static IReadOnlyDictionary<string, string>? DeserializeData(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            return JsonSerializer.Deserialize<Dictionary<string, string>>(json);
        }
    }
}
