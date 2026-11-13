using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Application.Common;

/// <summary>What the agency reads when its own AI model fails. Each names the fix.</summary>
public static class AiMessages
{
    public static string For(AiFailure failure) => failure switch
    {
        AiFailure.InvalidKey => "Your AI provider didn't accept the key. Check it in Settings → AI model and paste it again.",
        AiFailure.NoAccess => "Your AI account can't use this model. Pick another model in Settings → AI model, or check your plan with the provider.",
        AiFailure.Quota => "Your AI account has run out of credit or hit its usage limit. Check billing with your provider, then try again.",
        AiFailure.Unavailable => "Your AI provider is busy or down right now. Please try again in a few minutes.",
        AiFailure.UnknownModel => "Your AI provider doesn't recognise this model name. Pick one from the list in Settings → AI model.",
        AiFailure.BadRequest => "Your AI model couldn't handle this request. Try another model in Settings → AI model.",
        AiFailure.Refused => "Your AI model declined this request. Try another model, or reword the tour details.",
        AiFailure.Unreachable => "We couldn't reach your AI service. Check its web address in Settings → AI model.",
        AiFailure.BadOutput => "Your AI model's answer wasn't in the expected format. Try a more capable model in Settings → AI model.",
        AiFailure.ImagesNotSupported => "Your AI model can't look at photos. Pick a model that understands images, or turn off media tagging in Settings → AI model.",
        _ => "Your AI model couldn't finish this. Please try again.",
    };

    public static readonly IReadOnlyList<string> All = [.. Enum.GetValues<AiFailure>().Select(For).Distinct()];
}
