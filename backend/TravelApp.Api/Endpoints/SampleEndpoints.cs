using MediatR;
using Microsoft.AspNetCore.Mvc;
using TravelApp.Api.Authorization;
using TravelApp.Application.Features.Samples;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Samples;

namespace TravelApp.Api.Endpoints;

public sealed record UpdateSampleRequest(string? ExampleCaption);

/// <summary>Example posts that guide the AI's style, one per format (agency-wide or for one campaign).</summary>
public static class SampleEndpoints
{
    /// <summary>Above the 200 MB video limit, so oversized files get a friendly validation error.</summary>
    private const long MaxRequestBytes = 210L * 1024 * 1024;

    public static IEndpointRouteBuilder MapSampleEndpoints(this IEndpointRouteBuilder app)
    {
        var samples = app.MapGroup("/samples").WithTags("Sample posts").RequireAuthorization();

        // Agency samples by default; ?campaignId= a campaign's own; ?ids=a,b specific ones (the builder's uploads).
        samples.MapGet("/", async (Guid? campaignId, string? ids, ISender sender, CancellationToken ct) =>
        {
            var idList = ids?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).ToList();
            return TypedResults.Ok(await sender.Send(new ListSamplesQuery(campaignId, idList), ct));
        });

        samples.MapPost("/", async (IFormFileCollection files, [FromForm] PostFormat format, [FromForm] SampleScope? scope, [FromForm] string? exampleCaption, ISender sender, CancellationToken ct) =>
            {
                var uploads = new List<SampleUpload>();
                try
                {
                    foreach (var file in files) uploads.Add(new SampleUpload(file.OpenReadStream(), file.Length, file.FileName));
                    var sample = await sender.Send(new UploadSampleCommand(format, scope ?? SampleScope.Agency, uploads, exampleCaption), ct);
                    return TypedResults.Created($"/api/samples/{sample.Id}", sample);
                }
                finally
                {
                    foreach (var upload in uploads) await upload.Content.DisposeAsync();
                }
            })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxRequestBytes })
            .RequireAuthorization(TeamPolicies.Edit);

        samples.MapPut("/{id:guid}", async (Guid id, UpdateSampleRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new UpdateSampleCaptionCommand(id, body.ExampleCaption), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        samples.MapPost("/{id:guid}/retry", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new RetrySampleCommand(id), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        samples.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new DeleteSampleCommand(id), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.Edit);

        return app;
    }
}
