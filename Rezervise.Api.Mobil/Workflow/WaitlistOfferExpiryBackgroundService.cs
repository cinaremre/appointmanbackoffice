using Rezervise.Application.Features.Capacity;

namespace Rezervise.Api.Workflow;

public sealed class WaitlistOfferExpiryBackgroundService(IServiceScopeFactory scopes, ILogger<WaitlistOfferExpiryBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<WaitlistSweep>().Run(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<Rebooking>().Sweep(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<ReengagementSweep>().Run(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Bekleme listesi taraması başarısız."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
