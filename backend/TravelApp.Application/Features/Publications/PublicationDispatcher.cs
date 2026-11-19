using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Publications;

/// <summary>
/// Hands one due publication to the n8n publish workflow. Used for "publish now", retries and the
/// background scheduler. The publication is first claimed (Scheduled → Publishing, saved with its
/// xmin concurrency token), so two dispatchers can never send the same publication twice.
/// </summary>
internal sealed class PublicationDispatcher(
    IApplicationDbContext db,
    IWorkflowDispatcher workflows,
    ITokenProtector tokenProtector,
    IMediaStorage storage,
    TimeProvider time,
    WhatsApp.WhatsAppLinks whatsAppLinks,
    ILogger<PublicationDispatcher> logger)
{
    public async Task DispatchAsync(Publication publication)
    {
        // Not cancellable: once claimed, abandoning halfway would strand it in Publishing.
        var ct = CancellationToken.None;

        publication.BeginDispatch(time.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogInformation("Publication {PublicationId} was claimed by another dispatcher", publication.Id);
            return;
        }

        try
        {
            var request = await BuildRequestAsync(publication, ct);
            await workflows.DispatchPublishAsync(request, ct);
            logger.LogInformation("Dispatched publication {PublicationId} (attempt {Attempt})", publication.Id, publication.Attempts);
        }
        catch (Exception ex) when (ex is UpstreamServiceException or PublishPreparationException)
        {
            logger.LogWarning(ex, "Dispatch of publication {PublicationId} failed", publication.Id);
            publication.DispatchFailed(ex.Message, time.GetUtcNow());
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task<PublishWorkflowRequest> BuildRequestAsync(Publication publication, CancellationToken ct)
    {
        var post = await db.Posts.AsNoTracking().SingleOrDefaultAsync(p => p.Id == publication.PostId, ct)
            ?? throw new PublishPreparationException("The post was deleted.");
        var account = await db.MetaAccounts.AsNoTracking().SingleOrDefaultAsync(m => m.Id == publication.MetaAccountId, ct)
            ?? throw new PublishPreparationException("The Meta account was disconnected.");
        if (account.IsTokenExpired(time.GetUtcNow()))
            throw new PublishPreparationException("The Meta connection has expired. Reconnect the account, then retry.");

        var fileIds = post.OwnedMediaFileIds.ToList();
        var paths = await db.MediaFiles.AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.RelativePath, ct);
        string UrlOf(PostAsset a) => a.MediaFileId is { } id && paths.TryGetValue(id, out var path)
            ? storage.GetPublicUrl(path)
            : a.ExternalUrl ?? throw new PublishPreparationException("A media file of this post is missing.");

        string token;
        try
        {
            token = tokenProtector.Unprotect(account.ProtectedAccessToken);
        }
        catch (Exception ex)
        {
            // Data Protection keys lost/rotated away: the stored token can't be read any more.
            throw new PublishPreparationException("The stored Meta token can't be decrypted. Reconnect the account.", ex);
        }

        // Chat ads: the greeting and the message the customer's WhatsApp opens with (current settings).
        string? adGreeting = null, adPrefilled = null;
        if (publication.CreateAd && publication.AdGoal == AdGoal.WhatsAppChats)
        {
            var settings = await db.AgencyWhatsAppSettings.AsNoTracking().SingleOrDefaultAsync(s => s.AgencyId == publication.AgencyId, ct);
            adGreeting = settings?.GreetingOrDefault ?? Domain.Agencies.AgencyWhatsAppSettings.DefaultAdGreeting;
            var (link, _) = await whatsAppLinks.ForPostAsync(publication.AgencyId, post.Id, ct, requireLinksOn: false);
            adPrefilled = link?.Message;
        }

        var media = post.Assets.Where(a => a.Role != PostAssetRole.Thumbnail).OrderBy(a => a.Order).Select(UrlOf).ToList();
        var thumbnail = post.Assets.FirstOrDefault(a => a.Role == PostAssetRole.Thumbnail) is { } t ? UrlOf(t) : null;

        return new PublishWorkflowRequest(
            publication.Id,
            post.Id,
            post.Format.ToString(),
            media,
            thumbnail,
            publication.Caption,
            token,
            account.FacebookPageId,
            account.InstagramBusinessAccountId,
            publication.CreateAd ? account.AdAccountId : null,
            publication.Platforms.HasFlag(PublishPlatforms.Facebook),
            publication.Platforms.HasFlag(PublishPlatforms.Instagram),
            publication.CreateAd,
            publication.DailyBudget,
            publication.InstagramCaption,
            publication.AdGoal.ToString(),
            publication.AdCountries,
            publication.AdCaption,
            adGreeting,
            adPrefilled);
    }
}

/// <summary>The publication can't be sent as-is (deleted post, expired token…); recorded on it, not thrown to callers.</summary>
internal sealed class PublishPreparationException(string message, Exception? inner = null) : Exception(message, inner);
