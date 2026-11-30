using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Features.WhatsApp.Assistant;

namespace TravelApp.Infrastructure.WhatsApp;

/// <summary>
/// Every 2 s: answers WhatsApp chats whose short wait is over (and stores customer photos and voice
/// notes). Chat needs a faster beat than the 30-second publication scheduler. Each tick has its own scope.
/// </summary>
internal sealed class WhatsAppAssistantWorker(IServiceScopeFactory scopes, Microsoft.Extensions.Options.IOptions<TravelApp.Infrastructure.Background.BackgroundOptions> pace, ILogger<WhatsAppAssistantWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(pace.Value.Pace(Interval));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var handled = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ProcessDueAssistantRepliesCommand(), stoppingToken);
                if (handled > 0) logger.LogInformation("WhatsApp assistant worked through {Count} chat(s)", handled);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "WhatsApp assistant tick failed");
            }
        }
    }
}
