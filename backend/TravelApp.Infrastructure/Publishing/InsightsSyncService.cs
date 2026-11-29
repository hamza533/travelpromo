using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Features.Insights;

namespace TravelApp.Infrastructure.Publishing;

/// <summary>
/// Hourly check that pulls insights for every agency whose last sync is a day old. Separate from
/// the 30 s publication scheduler so a slow Graph sync never delays a scheduled post. Each agency
/// runs in its own DI scope (fresh DbContext), so one agency's failure can't affect the next.
/// </summary>
internal sealed class InsightsSyncService(IServiceScopeFactory scopes, Microsoft.Extensions.Options.IOptions<TravelApp.Infrastructure.Background.BackgroundOptions> pace, ILogger<InsightsSyncService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(StartupDelay, stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(pace.Value.Pace(Interval));
        do
        {
            try
            {
                IReadOnlyList<Guid> agencies;
                await using (var scope = scopes.CreateAsyncScope())
                    agencies = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetInsightsAgenciesQuery(), stoppingToken);

                var synced = 0;
                foreach (var agencyId in agencies)
                {
                    try
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        if (await scope.ServiceProvider.GetRequiredService<ISender>().Send(new SyncAgencyInsightsCommand(agencyId), stoppingToken)) synced++;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogWarning(ex, "Insights sync failed for agency {AgencyId}", agencyId);
                    }
                }
                if (synced > 0) logger.LogInformation("Insights synced for {Count} agency(ies)", synced);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Insights sync tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
