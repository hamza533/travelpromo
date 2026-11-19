using System.Text.Json.Nodes;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Features.AiModels;

public sealed record AiModelSettingsDto(
    bool UsingOwnModel,
    AiProvider? Provider,
    string? Model,
    string? BaseUrl,
    string? KeyHint,
    bool UseForCopy,
    bool UseForDrafts,
    bool UseForTagging,
    DateTimeOffset? LastTestedAt,
    bool? LastTestOk,
    string? LastTestMessage,
    IReadOnlyList<AiProviderInfo> Providers,
    bool UseForChat = false);

public sealed record AiModelTestResult(bool Ok, string Message);

internal static class AiModelSettingsMapping
{
    public static AiModelSettingsDto ToDto(AgencyAiSettings? s) => s is null
        ? new(false, null, null, null, null, false, false, false, null, null, null, AiProviderCatalog.All)
        : new(true, s.Provider, s.Model, s.BaseUrl, s.KeyHint, s.UseForCopy, s.UseForDrafts, s.UseForTagging, s.LastTestedAt, s.LastTestOk, s.LastTestMessage, AiProviderCatalog.All, s.UseForChat);
}

// ── Read ──────────────────────────────────────────────────────────────────────

public sealed record GetAiModelSettingsQuery : IRequest<AiModelSettingsDto>;

internal sealed class GetAiModelSettingsHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<GetAiModelSettingsQuery, AiModelSettingsDto>
{
    public async Task<AiModelSettingsDto> Handle(GetAiModelSettingsQuery request, CancellationToken cancellationToken) =>
        AiModelSettingsMapping.ToDto(await db.AgencyAiSettings.AsNoTracking().SingleOrDefaultAsync(s => s.AgencyId == currentUser.AgencyId, cancellationToken));
}

// ── Save / remove (Owner only, enforced by the endpoint policy) ───────────────

/// <summary>Turns on (or changes) the agency's own model. A null <see cref="ApiKey"/> keeps the saved key.</summary>
public sealed record SaveAiModelSettingsCommand(
    AiProvider Provider,
    string Model,
    string? BaseUrl,
    string? ApiKey,
    bool UseForCopy,
    bool UseForDrafts,
    bool UseForTagging,
    bool UseForChat = false) : IRequest<AiModelSettingsDto>;

internal sealed class SaveAiModelSettingsValidator : AbstractValidator<SaveAiModelSettingsCommand>
{
    public SaveAiModelSettingsValidator(IAiModelClient client)
    {
        RuleFor(x => x.Provider).IsInEnum().WithMessage("Choose an AI provider.");
        RuleFor(x => x.Model).NotEmpty().WithMessage("Choose a model.").MaximumLength(AgencyAiSettings.MaxModelLength);
        RuleFor(x => x.ApiKey).MaximumLength(1000).WithMessage("That key is too long. Copy it again from your provider.");
        When(x => x.Provider == AiProvider.Custom, () =>
            RuleFor(x => x.BaseUrl).NotEmpty().WithMessage("Enter the web address of your AI service.")
                .Must(url => client.CheckBaseUrl(url!) is null).WithMessage((_, url) => client.CheckBaseUrl(url!) ?? string.Empty));
        RuleFor(x => x).Must(x => x.UseForCopy || x.UseForDrafts || x.UseForTagging || x.UseForChat)
            .WithName("useForCopy").WithMessage("Pick at least one job for your own model.");
    }
}

internal sealed class SaveAiModelSettingsHandler(IApplicationDbContext db, ICurrentUser currentUser, ITokenProtector protector, TimeProvider time)
    : IRequestHandler<SaveAiModelSettingsCommand, AiModelSettingsDto>
{
    public async Task<AiModelSettingsDto> Handle(SaveAiModelSettingsCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var key = string.IsNullOrWhiteSpace(request.ApiKey) ? null : request.ApiKey.Trim();
        var settings = await db.AgencyAiSettings.SingleOrDefaultAsync(s => s.AgencyId == currentUser.AgencyId, cancellationToken);

        // A key belongs to one service: never send it to another provider or another custom address.
        if (settings is not null && key is null && !settings.KeyFits(request.Provider, request.BaseUrl))
            throw new ValidationException([new ValidationFailure("apiKey", settings.Provider != request.Provider
                ? "Paste your API key for the new provider."
                : "Paste your API key again for the new address.")]);
        if (settings is null && key is null)
            throw new ValidationException([new ValidationFailure("apiKey", "Paste your API key.")]);

        var protectedKey = key is null ? null : protector.Protect(key);
        var hint = key is null ? null : AgencyAiSettings.HintOf(key);
        if (settings is null)
        {
            settings = AgencyAiSettings.Create(currentUser.AgencyId, request.Provider, request.Model, request.BaseUrl, protectedKey!, hint!,
                request.UseForCopy, request.UseForDrafts, request.UseForTagging, currentUser.UserId, now, request.UseForChat);
            db.AgencyAiSettings.Add(settings);
        }
        else
        {
            settings.Update(request.Provider, request.Model, request.BaseUrl, protectedKey, hint,
                request.UseForCopy, request.UseForDrafts, request.UseForTagging, currentUser.UserId, now, request.UseForChat);
        }
        await db.SaveChangesAsync(cancellationToken);
        return AiModelSettingsMapping.ToDto(settings);
    }
}

/// <summary>Back to the built-in AI; the saved key is deleted.</summary>
public sealed record RemoveAiModelSettingsCommand : IRequest<AiModelSettingsDto>;

internal sealed class RemoveAiModelSettingsHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<RemoveAiModelSettingsCommand, AiModelSettingsDto>
{
    public async Task<AiModelSettingsDto> Handle(RemoveAiModelSettingsCommand request, CancellationToken cancellationToken)
    {
        var settings = await db.AgencyAiSettings.SingleOrDefaultAsync(s => s.AgencyId == currentUser.AgencyId, cancellationToken);
        if (settings is not null)
        {
            db.AgencyAiSettings.Remove(settings);
            await db.SaveChangesAsync(cancellationToken);
        }
        return AiModelSettingsMapping.ToDto(null);
    }
}

// ── Test and list (try a key before or after saving) ──────────────────────────

/// <summary>
/// Shared by test and list: the provider fields typed in the form, falling back to the saved
/// settings for anything left empty (the saved key only for the same provider).
/// </summary>
public abstract record AiModelProbe(AiProvider? Provider, string? Model, string? BaseUrl, string? ApiKey);

internal sealed class AiModelProbeResolver(IApplicationDbContext db, ICurrentUser currentUser, ITokenProtector protector, IAiModelClient client)
{
    public async Task<(AiModelTarget Target, AgencyAiSettings? Saved, bool UsesSavedTarget)> ResolveAsync(AiModelProbe probe, bool needModel, CancellationToken cancellationToken)
    {
        var saved = await db.AgencyAiSettings.SingleOrDefaultAsync(s => s.AgencyId == currentUser.AgencyId, cancellationToken);
        var provider = probe.Provider ?? saved?.Provider ?? throw new ValidationException([new ValidationFailure("provider", "Choose an AI provider.")]);
        var sameProvider = saved is not null && saved.Provider == provider;
        var baseUrl = AgencyAiSettings.NormalizeBaseUrl(!string.IsNullOrWhiteSpace(probe.BaseUrl) ? probe.BaseUrl : sameProvider ? saved!.BaseUrl : null);
        // The saved key is only ever sent to the service it was saved for (same provider and address).
        var keyFits = saved is not null && saved.KeyFits(provider, baseUrl);
        var key = !string.IsNullOrWhiteSpace(probe.ApiKey) ? probe.ApiKey.Trim()
            : keyFits ? protector.Unprotect(saved!.ProtectedApiKey)
            : throw new ValidationException([new ValidationFailure("apiKey", sameProvider ? "Paste your API key again for the new address." : "Paste your API key first.")]);
        var model = !string.IsNullOrWhiteSpace(probe.Model) ? probe.Model.Trim() : sameProvider ? saved!.Model : needModel
            ? throw new ValidationException([new ValidationFailure("model", "Choose a model first.")]) : "-";

        if (AiProviderCatalog.Get(provider).NeedsBaseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl)) throw new ValidationException([new ValidationFailure("baseUrl", "Enter the web address of your AI service.")]);
            if (client.CheckBaseUrl(baseUrl) is { } problem) throw new ValidationException([new ValidationFailure("baseUrl", problem)]);
        }

        var usesSaved = keyFits && string.IsNullOrWhiteSpace(probe.ApiKey) && model == saved!.Model;
        return (AiProviderCatalog.Target(provider, model, baseUrl, key), saved, usesSaved);
    }
}

public sealed record TestAiModelCommand(AiProvider? Provider, string? Model, string? BaseUrl, string? ApiKey)
    : AiModelProbe(Provider, Model, BaseUrl, ApiKey), IRequest<AiModelTestResult>;

internal sealed class TestAiModelHandler(IApplicationDbContext db, AiModelProbeResolver resolver, IAiModelClient client, TimeProvider time, ILogger<TestAiModelHandler> logger)
    : IRequestHandler<TestAiModelCommand, AiModelTestResult>
{
    private static readonly JsonObject Schema = new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject { ["reply"] = new JsonObject { ["type"] = "string" } },
        ["required"] = new JsonArray("reply"),
        ["additionalProperties"] = false,
    };

    public async Task<AiModelTestResult> Handle(TestAiModelCommand request, CancellationToken cancellationToken)
    {
        var (target, saved, usesSaved) = await resolver.ResolveAsync(request, needModel: true, cancellationToken);
        AiModelTestResult result;
        try
        {
            var json = await client.GenerateJsonAsync(target,
                new AiPrompt("You check that a connection works. Answer in JSON.", "Reply with the word OK.", [], Schema, null, 200),
                TimeSpan.FromSeconds(45), cancellationToken);
            JsonNode.Parse(json); // a valid structured answer is the whole test
            result = new(true, $"Connected. {AiProviderCatalog.Get(target.Provider).Name} answered with {target.Model}.");
        }
        catch (AiProviderException ex)
        {
            logger.LogInformation("AI model test failed for {Provider}/{Model}: {Failure} {Detail}", target.Provider, target.Model, ex.Failure, ex.Message);
            result = new(false, AiMessages.For(ex.Failure));
        }

        if (usesSaved && saved is not null)
        {
            saved.RecordTest(result.Ok, result.Message, time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }
        return result;
    }
}

public sealed record ListAiModelsCommand(AiProvider? Provider, string? BaseUrl, string? ApiKey)
    : AiModelProbe(Provider, null, BaseUrl, ApiKey), IRequest<IReadOnlyList<string>>;

internal sealed class ListAiModelsHandler(AiModelProbeResolver resolver, IAiModelClient client, ILogger<ListAiModelsHandler> logger)
    : IRequestHandler<ListAiModelsCommand, IReadOnlyList<string>>
{
    public async Task<IReadOnlyList<string>> Handle(ListAiModelsCommand request, CancellationToken cancellationToken)
    {
        var (target, _, _) = await resolver.ResolveAsync(request, needModel: false, cancellationToken);
        try
        {
            return await client.ListModelsAsync(target, cancellationToken);
        }
        catch (AiProviderException ex)
        {
            logger.LogInformation("Listing models failed for {Provider}: {Failure} {Detail}", target.Provider, ex.Failure, ex.Message);
            throw new Common.Exceptions.UpstreamServiceException(AiMessages.For(ex.Failure), ex);
        }
    }
}
