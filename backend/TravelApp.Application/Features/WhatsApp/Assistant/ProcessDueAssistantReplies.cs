using TravelApp.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Application.Features.WhatsApp.Assistant;

/// <summary>
/// One tick of the assistant: claims chats whose short wait is over and works through them,
/// a few at a time, each in its own scope. The database is the queue, so nothing is lost on restart.
/// </summary>
public sealed record ProcessDueAssistantRepliesCommand : IRequest<int>;

internal sealed class ProcessDueAssistantRepliesHandler(
    IApplicationDbContext db,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<ProcessDueAssistantRepliesHandler> logger) : IRequestHandler<ProcessDueAssistantRepliesCommand, int>
{
    private const int BatchSize = 8;
    private const int Parallelism = 4;
    /// <summary>A claim older than this was abandoned (crash, restart) and may be retried.</summary>
    public static readonly TimeSpan StaleClaim = TimeSpan.FromMinutes(2);

    public async Task<int> Handle(ProcessDueAssistantRepliesCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var stale = now - StaleClaim;
        var due = await db.WhatsAppConversations
            .Where(c => c.AssistantDueAt != null && c.AssistantDueAt <= now && (c.AssistantClaimedAt == null || c.AssistantClaimedAt < stale))
            .OrderBy(c => c.AssistantDueAt).Take(BatchSize).ToListAsync(cancellationToken);

        var claimed = new List<Guid>();
        foreach (var conversation in due)
        {
            conversation.ClaimForAssistant(now);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                claimed.Add(conversation.Id);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.DiscardChanges(); // another instance (or a new message) got there first
            }
        }

        await Parallel.ForEachAsync(claimed, new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = cancellationToken }, async (id, ct) =>
        {
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<AssistantRunner>().RunAsync(id, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The claim goes stale and the chat is retried later; one bad chat never blocks the rest.
                logger.LogError(ex, "WhatsApp assistant failed for conversation {ConversationId}", id);
            }
        });
        return claimed.Count;
    }
}
