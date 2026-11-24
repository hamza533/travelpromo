using TravelApp.Domain.Tours;
using MediatR;
using TravelApp.Api.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelApp.Application.Features.Folders;
using TravelApp.Application.Features.Media;
using TravelApp.Application.Features.Music;
using TravelApp.Application.Features.Tours;
using TravelApp.Domain.Media;

namespace TravelApp.Api.Endpoints;

public sealed record TourRequest(
    string Title, string Destination, int DurationDays, decimal PriceFrom, string Currency, string Itinerary,
    IReadOnlyList<string>? Highlights, string? TargetAudience, PriceBasis? PriceBasis = null); // null keeps the saved basis

public sealed record UpdateMediaRequest(string Title, IReadOnlyList<string>? Tags);

/// <summary>The agency's reusable inputs: the tour catalog and the media library.</summary>
public static class LibraryEndpoints
{
    /// <summary>Above the 500 MB video limit so oversized files get a friendly validation error, not a bare 413.</summary>
    private const long MaxUploadRequestBytes = 520L * 1024 * 1024;

    public static IEndpointRouteBuilder MapLibraryEndpoints(this IEndpointRouteBuilder app)
    {
        var tours = app.MapGroup("/tours").WithTags("Tours").RequireAuthorization();

        tours.MapGet("/", async (string? search, string? folder, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListToursQuery(search, FolderFilter.Parse(folder)), ct)));

        // AI draft from free text; returns details to review, saves nothing.
        tours.MapPost("/draft", async (DraftTourCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        tours.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetTourQuery(id), ct)));

        tours.MapPost("/", async (CreateTourCommand command, ISender sender, CancellationToken ct) =>
        {
            var tour = await sender.Send(command, ct);
            return TypedResults.Created($"/api/tours/{tour.Id}", tour);
        }).RequireAuthorization(TeamPolicies.Edit);

        tours.MapPut("/{id:guid}", async (Guid id, TourRequest b, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new UpdateTourCommand(
                id, b.Title, b.Destination, b.DurationDays, b.PriceFrom, b.Currency, b.Itinerary, b.Highlights, b.TargetAudience, b.PriceBasis), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        tours.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new DeleteTourCommand(id), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.Edit);

        var media = app.MapGroup("/media").WithTags("Media library").RequireAuthorization();

        media.MapGet("/", async (MediaAssetType? type, MediaAssetStatus? status, string? search, string? tag, string? folder, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListMediaQuery(type, status, search, tag, FolderFilter.Parse(folder)), ct)));

        media.MapGet("/tags", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListMediaTagsQuery(), ct)));

        // Multipart: file + optional title and comma-separated tags. Bearer-token API, so no antiforgery.
        media.MapPost("/", async (IFormFile file, [FromForm] string? title, [FromForm] string? tags, [FromForm] Guid? folderId, ISender sender, CancellationToken ct) =>
            {
                await using var content = file.OpenReadStream();
                var tagList = tags?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var asset = await sender.Send(new UploadMediaCommand(content, file.Length, file.FileName, title, tagList, folderId), ct);
                return TypedResults.Created($"/api/media/{asset.Id}", asset);
            })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadRequestBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxUploadRequestBytes })
            .RequireAuthorization(TeamPolicies.Edit);

        media.MapPut("/{id:guid}", async (Guid id, UpdateMediaRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new UpdateMediaCommand(id, body.Title, body.Tags), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        media.MapPost("/{id:guid}/reprocess", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Accepted($"/api/media/{id}", await sender.Send(new ReprocessMediaCommand(id), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        media.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new DeleteMediaCommand(id), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.Edit);

        // The agency's own Reel soundtracks.
        var music = app.MapGroup("/music").WithTags("Music").RequireAuthorization();

        music.MapGet("/", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListMusicQuery(), ct)));

        music.MapPost("/", async (IFormFile file, [FromForm] string? title, [FromForm] MusicMood? mood, ISender sender, CancellationToken ct) =>
            {
                await using var content = file.OpenReadStream();
                var track = await sender.Send(new UploadMusicCommand(content, file.Length, file.FileName, title, mood), ct);
                return TypedResults.Created($"/api/music/{track.Id}", track);
            })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxMusicRequestBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxMusicRequestBytes })
            .RequireAuthorization(TeamPolicies.Edit);

        music.MapPut("/{id:guid}", async (Guid id, UpdateMusicRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new UpdateMusicCommand(id, body.Title, body.Mood), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        music.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new DeleteMusicCommand(id), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.Edit);

        return app;
    }

    /// <summary>Above the 15 MB music limit so oversized files get a friendly validation error.</summary>
    private const long MaxMusicRequestBytes = 17L * 1024 * 1024;
}

public sealed record UpdateMusicRequest(string Title, MusicMood Mood);
