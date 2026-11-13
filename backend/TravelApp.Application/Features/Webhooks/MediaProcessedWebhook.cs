using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Media;

namespace TravelApp.Application.Features.Webhooks;

public enum ProcessedFileRole
{
    /// <summary>Normalized video (H.264, ≤1080p, no audio) that replaces the original upload.</summary>
    Video,
    /// <summary>Still frame for grids.</summary>
    Poster,
}

public sealed record ProcessedFile(string RelativePath, string ContentType, ProcessedFileRole Role, int? Width, int? Height);

/// <summary>
/// n8n callback once an upload was normalized by the renderer and (optionally) analysed by Gemini.
/// AI fields are optional: when Gemini is unavailable the asset is still usable with the user's tags.
/// </summary>
public sealed record MediaProcessedWebhookCommand(
    Guid AssetId,
    bool Succeeded,
    string? Error,
    int? Width,
    int? Height,
    double? DurationSeconds,
    IReadOnlyList<ProcessedFile>? Files,
    IReadOnlyList<string>? AiTags,
    string? AiDescription,
    float[]? Embedding,
    // Why AI analysis was skipped (missing key, quota…); the asset is still usable.
    string? AiError = null) : IRequest<WebhookAck>;

internal sealed class MediaProcessedWebhookValidator : AbstractValidator<MediaProcessedWebhookCommand>
{
    private static readonly string[] ContentTypes = ["video/mp4", "image/jpeg"];

    public MediaProcessedWebhookValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Error).MaximumLength(2000);
        RuleFor(x => x.AiTags).Must(t => t is null || t.Count <= 40);
        RuleFor(x => x.AiDescription).MaximumLength(2000);
        RuleFor(x => x.Embedding).Must(e => e is null || e.Length == MediaAsset.EmbeddingDimensions)
            .WithMessage($"Embeddings must have {MediaAsset.EmbeddingDimensions} dimensions.");
        When(x => x.Succeeded, () =>
        {
            RuleFor(x => x.Width).NotNull().GreaterThan(0);
            RuleFor(x => x.Height).NotNull().GreaterThan(0);
            RuleFor(x => x.Files).Must(f => f is null || f.Count <= 2);
            RuleForEach(x => x.Files).ChildRules(file =>
            {
                file.RuleFor(f => f.RelativePath).NotEmpty().MaximumLength(400)
                    .Must(path => !path.Contains("..") && !path.StartsWith('/') && !path.Contains('\\'))
                    .WithMessage("Invalid media path.");
                file.RuleFor(f => f.ContentType).Must(ContentTypes.Contains).WithMessage("Only MP4 and JPEG outputs are accepted.");
                file.RuleFor(f => f.Role).IsInEnum();
            });
        });
    }
}

internal sealed class MediaProcessedWebhookHandler(
    IApplicationDbContext db,
    IMediaStorage storage,
    TimeProvider time,
    ILogger<MediaProcessedWebhookHandler> logger) : IRequestHandler<MediaProcessedWebhookCommand, WebhookAck>
{
    public async Task<WebhookAck> Handle(MediaProcessedWebhookCommand request, CancellationToken cancellationToken)
    {
        var asset = await db.MediaAssets.SingleOrDefaultAsync(a => a.Id == request.AssetId, cancellationToken)
            ?? throw new NotFoundException(nameof(MediaAsset), request.AssetId);

        // Duplicate delivery, or the asset was retried/edited into another state meanwhile.
        if (asset.Status != MediaAssetStatus.Processing)
            return WebhookAck.Ignored($"Media is {asset.Status}.");

        var now = time.GetUtcNow();
        if (!string.IsNullOrEmpty(request.AiError))
            logger.LogWarning("Media {AssetId}: AI analysis incomplete: {AiError}", asset.Id, request.AiError);

        if (!request.Succeeded)
        {
            asset.FailProcessing(request.Error ?? "Processing failed without an error message.", now);
            await db.SaveChangesAsync(cancellationToken);
            return WebhookAck.Accepted();
        }

        // The renderer may only write below the agency's own render folder.
        var allowedPrefix = $"renders/{asset.AgencyId:N}/";
        Guid? videoId = null, posterId = null;
        foreach (var file in request.Files ?? [])
        {
            if (!file.RelativePath.StartsWith(allowedPrefix, StringComparison.Ordinal))
            {
                logger.LogWarning("Media {AssetId}: ignoring file outside the agency folder: {Path}", asset.Id, file.RelativePath);
                continue;
            }
            var size = await storage.GetSizeAsync(file.RelativePath, cancellationToken);
            if (size is null)
            {
                logger.LogWarning("Media {AssetId}: processed file not found: {Path}", asset.Id, file.RelativePath);
                continue;
            }
            var media = MediaFile.Create(asset.AgencyId, MediaKind.Upload, file.RelativePath, file.ContentType, size.Value, file.Width, file.Height, now);
            db.MediaFiles.Add(media);
            if (file.Role == ProcessedFileRole.Video) videoId = media.Id;
            else posterId = media.Id;
        }

        var replacedId = asset.CompleteProcessing(videoId, posterId, request.Width!.Value, request.Height!.Value, request.DurationSeconds, now);
        if (request.AiTags is { Count: > 0 } || request.AiDescription is not null || request.Embedding is not null)
            asset.ApplyAiAnalysis(request.AiTags ?? [], request.AiDescription, request.Embedding, now);

        // The normalized copy replaces the original upload: free its space.
        var replaced = replacedId is { } id ? await db.MediaFiles.SingleOrDefaultAsync(f => f.Id == id, cancellationToken) : null;
        if (replaced is not null) db.MediaFiles.Remove(replaced);

        await db.SaveChangesAsync(cancellationToken);
        if (replaced is not null) await storage.DeleteAsync(replaced.RelativePath, CancellationToken.None);
        return WebhookAck.Accepted();
    }
}
