using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Features.AiModels;
using TravelApp.Domain.Agencies;

namespace TravelApp.Infrastructure.Ai;

/// <summary>
/// The built-in model the API itself calls (section "Ai:BuiltIn"). The workflows have their own
/// copy of the same key. Production must use a paid key: WhatsApp's terms forbid customer
/// messages being used to train models, which free tiers may do.
/// </summary>
public sealed class BuiltInAiOptions
{
    public const string SectionName = "Ai:BuiltIn";
    public string? ApiKey { get; init; }
    public string Model { get; init; } = "gemini-flash-latest";
    /// <summary>Tried when the main model is busy or out of quota.</summary>
    public string? FallbackModel { get; init; } = "gemini-flash-lite-latest";
}

internal sealed class AiTargetResolver(
    IApplicationDbContext db,
    ITokenProtector protector,
    IOptions<BuiltInAiOptions> builtIn,
    ILogger<AiTargetResolver> logger) : IAiTargetResolver
{
    public async Task<AiTargetChain?> ResolveAsync(Guid agencyId, AiTask task, CancellationToken ct)
    {
        var own = await db.AgencyAiSettings.AsNoTracking().SingleOrDefaultAsync(s => s.AgencyId == agencyId, ct);
        if (own is not null && own.UsesOwnModelFor(task))
        {
            try
            {
                var key = protector.Unprotect(own.ProtectedApiKey);
                return new AiTargetChain([AiProviderCatalog.Target(own.Provider, own.Model, own.BaseUrl, key)], IsBuiltIn: false);
            }
            catch (Exception ex)
            {
                // A key that can't be read any more falls back to the built-in model rather than going silent.
                logger.LogWarning(ex, "The own AI key of agency {AgencyId} can't be decrypted; using the built-in model", agencyId);
            }
        }
        return BuiltIn();
    }

    public AiTargetChain? BuiltIn()
    {
        var o = builtIn.Value;
        if (string.IsNullOrWhiteSpace(o.ApiKey)) return null;
        var targets = new List<AiModelTarget> { AiProviderCatalog.Target(AiProvider.Gemini, o.Model, null, o.ApiKey) };
        if (!string.IsNullOrWhiteSpace(o.FallbackModel) && o.FallbackModel != o.Model)
            targets.Add(AiProviderCatalog.Target(AiProvider.Gemini, o.FallbackModel, null, o.ApiKey));
        return new AiTargetChain(targets, IsBuiltIn: true);
    }
}
