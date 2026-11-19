using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Common.Interfaces;

/// <summary>Models to try in order (the first that isn't busy or out of quota answers).</summary>
public sealed record AiTargetChain(IReadOnlyList<AiModelTarget> Targets, bool IsBuiltIn);

/// <summary>
/// Which model does a job for an agency: its own model when it switched that job on, otherwise the
/// built-in one (main model, then a lighter fallback). Null = no model is available.
/// </summary>
public interface IAiTargetResolver
{
    Task<AiTargetChain?> ResolveAsync(Guid agencyId, AiTask task, CancellationToken ct);

    /// <summary>The built-in model only (e.g. voice-note transcription, which needs audio support).</summary>
    AiTargetChain? BuiltIn();
}

public static class AiCalls
{
    /// <summary>Tries each model in turn; moves on only when one is busy or out of quota.</summary>
    /// <exception cref="AiProviderException">The last failure when no model answered.</exception>
    public static async Task<(string Json, AiModelTarget UsedTarget)> GenerateWithFallbackAsync(
        IAiModelClient client, AiTargetChain chain, AiPrompt prompt, TimeSpan timeout, CancellationToken ct)
    {
        AiProviderException? last = null;
        foreach (var target in chain.Targets)
        {
            try
            {
                return (await client.GenerateJsonAsync(target, prompt, timeout, ct), target);
            }
            catch (AiProviderException ex) when (ex.Failure is AiFailure.Unavailable or AiFailure.Quota)
            {
                last = ex;
            }
        }
        throw last ?? new AiProviderException(AiFailure.Unavailable, "No AI model is available.");
    }
}
