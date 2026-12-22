using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using System.Text.Json;

namespace Rezervise.Application.Common.Services
{
    /// <summary>
    /// <see cref="IPushQueue"/>'nun veritabanı tabanlı uygulaması. Bildirim
    /// <c>PushNotifications</c> tablosuna yazılır ve kayıt kalıcı olduktan
    /// sonra döner; uygulama yeniden başlasa da bekleyen bildirim kaybolmaz.
    /// </summary>
    public sealed class PushOutboxQueue : IPushQueue
    {
        private readonly IRepository<PushNotification> _outbox;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeService _clock;

        public PushOutboxQueue(
            IRepository<PushNotification> outbox,
            IUnitOfWork unitOfWork,
            IDateTimeService clock)
        {
            _outbox = outbox;
            _unitOfWork = unitOfWork;
            _clock = clock;
        }

        public async Task<bool> EnqueueAsync(PushMessage message, CancellationToken cancellationToken = default)
        {
            if (message is null)
                return false;

            string? dataJson = null;
            if (message.Data is { Count: > 0 })
                dataJson = JsonSerializer.Serialize(message.Data);

            try
            {
                var entry = new PushNotification(
                    message.UserId,
                    message.Token,
                    message.Title,
                    message.Body,
                    dataJson,
                    _clock.UtcNow);

                await _outbox.AddAsync(entry, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return true;
            }
            catch (DomainException)
            {
                return false;
            }
        }
    }
}
