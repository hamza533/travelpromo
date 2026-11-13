using System.Text.RegularExpressions;

namespace TravelApp.Application.Common;

/// <summary>Where an error happened: picks the wording of the fallback message.</summary>
public enum ErrorArea
{
    General,
    Generation,
    Publishing,
    Media,
    Ads,
    Insights,
    TourDraft,
}

/// <summary>
/// Turns error text from the automation, the AI, Facebook or the renderer into a short message a
/// customer understands. The raw text stays in the database and logs for support; only the
/// friendly version is sent to the app. Text that is already plain language passes through.
/// </summary>
public static partial class FriendlyErrors
{
    /// <summary>Words and patterns that only make sense to engineers.</summary>
    /// <remarks>
    /// A bare number is never "technical" (prices, limits and sizes are normal copy); only a
    /// status code in context is: "HTTP 503", "status 429", "502 - …", "(#100)".
    /// </remarks>
    [GeneratedRegex(@"\b(gemini|omni|veo|google|pexels|pixabay|n8n|workflow|webhook|remotion|ffmpeg|ffprobe|renderer|graph|oauth|token|json|api|http|https|exception|stack|null|undefined|uuid|guid|endpoint|payload|status code|act_\d+)\b|\b(?:status|code|error)\s*:?\s*[45]\d\d\b|\b[45]\d\d\s+-\s|\(#\d+\)|https?://|[A-Za-z]+Exception",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Technical();

    private static readonly ErrorArea[] FacebookAreas = [ErrorArea.Publishing, ErrorArea.Ads, ErrorArea.Insights];

    /// <summary>A rule applies only in the areas it was written for (null: everywhere).</summary>
    private sealed record Rule(ErrorArea[]? Areas, string[] Signals, Func<ErrorArea, string, string> Message);

    private static readonly Rule[] Rules =
    [
        // Ad account money problems first: "insufficient funds" must not read as a permission issue.
        new([ErrorArea.Ads], ["insufficient funds", "payment method", "billing", "account is disabled", "spending limit"],
            (_, _) => "Facebook couldn't run this ad because of the ad account's payment settings. Check billing in Facebook Ads Manager."),
        new(null, ["429", "quota", "resource_exhausted", "rate limit", "too many requests", "spacing your requests", "high demand", "overloaded", "503"],
            (area, text) => FacebookAreas.Contains(area) ? "Facebook is busy right now. Please try again in a few minutes."
                : MentionsAi(text) ? "Our AI is busy right now. Please try again in a few minutes."
                : "One of the services we use is busy right now. Please try again in a few minutes."),
        new(FacebookAreas, ["error validating access token", "session has been invalidated", "token expired", "access token has expired", "(#190)", "code 190"],
            (_, _) => "Your Facebook connection has expired. Reconnect the Page in Meta accounts, then try again."),
        new(FacebookAreas, ["(#10)", "(#200)", "not authorized", "requires pages_", "ads_management", "permission denied", "does not have permission", "insufficient permission"],
            (_, _) => "Facebook didn't allow this. Reconnect the Page in Meta accounts and make sure you manage it and its ad account."),
        new(null, ["unreachable", "didn't answer", "did not answer", "timed out", "timeout", "connection refused"],
            (_, _) => "This took too long to finish. Please try again in a moment."),
        new([ErrorArea.Generation], ["no portrait results", "no stock media", "no ready media", "no library media", "no usable posts"],
            (_, _) => "We couldn't find enough suitable footage for this tour. Try the Blend footage option, or upload a few more photos or clips."),
        new([ErrorArea.Media], ["no picture", "could not extract a frame", "couldn't process this file", "invalid data found", "unsupported"],
            (_, _) => "We couldn't read this file. Try another photo or video (JPG, PNG, MP4 or MOV)."),
    ];

    private static bool MentionsAi(string lower) =>
        lower.Contains("gemini") || lower.Contains("concepts") || lower.Contains("ai model") || lower.Contains("embed") || lower.Contains("tag media") || lower.Contains("draft");

    /// <summary>The friendly message for a stored or thrown error, or null when there is none.</summary>
    public static string? For(string? raw, ErrorArea area = ErrorArea.General)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = raw.Trim();
        var lower = text.ToLowerInvariant();

        // Errors from the agency's own AI model already say what to fix; keep that sentence
        // even when the automation wrapped it in a step name and status code.
        foreach (var message in AiMessages.All)
            if (text.Contains(message, StringComparison.Ordinal))
                return message;

        foreach (var rule in Rules)
            if ((rule.Areas is null || rule.Areas.Contains(area)) && rule.Signals.Any(lower.Contains))
                return rule.Message(area, lower);

        return IsPlainLanguage(text) ? text : Fallback(area);
    }

    /// <summary>True for text with no tool names, codes or URLs (written for customers already).</summary>
    public static bool IsPlainLanguage(string text) => !Technical().IsMatch(text);

    public static string Fallback(ErrorArea area) => area switch
    {
        ErrorArea.Generation => "Something went wrong while creating your posts. Please try again.",
        ErrorArea.Publishing => "This post couldn't be published. Please try again, or reconnect the Page in Meta accounts if it keeps happening.",
        ErrorArea.Media => "We couldn't finish preparing this file. Please try again, or upload it once more.",
        ErrorArea.Ads => "We couldn't update this ad from Facebook. Please try again in a few minutes.",
        ErrorArea.Insights => "Some numbers couldn't be loaded from Facebook. They'll update on the next refresh.",
        ErrorArea.TourDraft => "The AI couldn't turn your notes into a tour. Try rewording them, or fill in the form yourself.",
        _ => "Something went wrong on our side. Please try again.",
    };
}
