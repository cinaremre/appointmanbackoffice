using Rezervise.Application.Common.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Rezervise.Api.Push
{
    /// <summary>
    /// Kalıcı push kuyruğunu periyodik olarak boşaltır. Gönderim mantığı
    /// <see cref="IPushDispatcher"/> içindedir; bu servis yalnızca zamanlama yapar.
    /// Kuyrukta iş varken art arda işler, yoksa kısa süre bekler.
    /// Gönderimi yalnızca bu host yapar; BackOffice yalnızca kuyruğa yazar.
    /// </summary>
    public sealed class PushBackgroundService : BackgroundService
    {
        private const int BatchSize = 50;
        private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(5);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<PushBackgroundService> _logger;

        public PushBackgroundService(
            IServiceScopeFactory scopeFactory,
            ILogger<PushBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var processed = 0;

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var dispatcher = scope.ServiceProvider.GetRequiredService<IPushDispatcher>();

                    processed = await dispatcher.DispatchDueAsync(BatchSize, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Push kuyruğu işlenirken hata oluştu; yeniden denenecek.");
                }

                if (processed >= BatchSize)
                    continue;

                try
                {
                    await Task.Delay(IdleDelay, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }
}
