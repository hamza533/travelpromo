using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Features.Media;
using TravelApp.Application.Features.MetaAccounts;
using TravelApp.Application.Features.Publications;

namespace TravelApp.Infrastructure.Publishing;

/// <summary>
/// Every 30 s: dispatches due scheduled publications and fails ones whose workflow never answered.
/// Each tick runs in its own DI scope (fresh DbContext). Single-instance by design (one VPS); the
/// publications' concurrency token still prevents a double dispatch if two instances ever overlap.
/// </summary>
internal sealed class PublicationScheduler(IServiceScopeFactory scopes, Microsoft.Extensions.Options.IOptions<TravelApp.Infrastructure.Background.BackgroundOptions> pace, ILogger<PublicationScheduler> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(pace.Value.Pace(Interval));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                var dispatched = await sender.Send(new ProcessScheduledPublicationsCommand(), stoppingToken);
                if (dispatched > 0) logger.LogInformation("Scheduler dispatched {Count} publication(s)", dispatched);
                await sender.Send(new FailStaleMediaProcessingCommand(), stoppingToken);
                await sender.Send(new TravelApp.Application.Features.Campaigns.FailStaleGenerationsCommand(), stoppingToken);
                await sender.Send(new TravelApp.Application.Features.Samples.CleanUpSamplesCommand(), stoppingToken);
                await sender.Send(new CheckMetaTokensCommand(), stoppingToken); // self-throttled to every 6 h
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Never let one bad tick (DB blip, bad row) stop the scheduler.
                logger.LogError(ex, "Publication scheduler tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
