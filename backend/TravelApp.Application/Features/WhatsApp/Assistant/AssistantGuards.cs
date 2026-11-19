using System.Globalization;
using System.Text.RegularExpressions;

namespace TravelApp.Application.Features.WhatsApp.Assistant;

/// <summary>Checks done in code, not left to the model: invented amounts and words that always need a person.</summary>
public static partial class AssistantGuards
{
    public const double MinConfidence = 0.55;
    /// <summary>Most assistant replies per agency per day (protects the built-in model and the agency's WhatsApp bill).</summary>
    public const int DailyReplyCap = 300;

    // Numbers of 3+ digits (thousand separators allowed) or with a k/lakh suffix — the shape of prices.
    // ...or any number written with k / lakh ("1.2 lakh", "85k").
    [GeneratedRegex(@"(?<![\w.])(?:(?:\d{1,3}(?:[,\s]\d{3})+|\d{3,})(?:\.\d+)?\s*(?<unit>k|lakh|lac)?|\d+(?:\.\d+)?\s*(?<unit>k|lakh|lac))\b", RegexOptions.IgnoreCase)]
    private static partial Regex Amount();

    [GeneratedRegex(@"\d[\d,\s]*(?:\.\d+)?\s*(?:k|lakh|lac)?", RegexOptions.IgnoreCase)]
    private static partial Regex AnyNumber();

    /// <summary>Amounts in the reply that appear nowhere in the facts (tour prices, notes, the customer's own messages).</summary>
    public static IReadOnlyList<string> UnverifiedAmounts(string reply, string facts)
    {
        var known = AnyNumber().Matches(facts).Select(m => Value(m.Value)).Where(v => v is not null).Select(v => v!.Value).ToHashSet();
        var result = new List<string>();
        foreach (Match m in Amount().Matches(reply))
        {
            var v = Value(m.Value);
            if (v is null || v < 100) continue;
            // A bare year ("June 2027") isn't a price; "2,000" or "2000k" still is.
            if (v is >= 1990 and <= 2100 && m.Value.Trim().Length == 4 && m.Value.Trim().All(char.IsAsciiDigit)) continue;
            if (!known.Contains(v.Value)) result.Add(m.Value.Trim());
        }
        return result;
    }

    [GeneratedRegex(@"^(?<n>[\d,\s]*\d(?:\.\d+)?)\s*(?<unit>k|lakh|lac)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Parts();

    /// <summary>"85,000" → 85000, "85k" → 85000, "1.5 lakh" → 150000.</summary>
    private static decimal? Value(string raw)
    {
        var m = Parts().Match(raw.Trim());
        if (!m.Success) return null;
        var multiplier = m.Groups["unit"].Value.ToLowerInvariant() switch
        {
            "k" => 1000m,
            "lakh" or "lac" => 100_000m,
            _ => 1m,
        };
        var digits = m.Groups["n"].Value.Replace(",", "").Replace(" ", "");
        return decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) ? n * multiplier : null;
    }

    // Words that always bring in a person, whatever the model decided (English, Urdu, Roman Urdu).
    private static readonly string[] HandoverWords =
    [
        "refund", "complaint", "complain", "cheated", "fraud", "scam", "lawyer", "police", "manager", "human", "real person", "agent",
        "talk to someone", "call me", "wapas paise", "paise wapas", "shikayat", "dhoka", "insaan se", "banda", "baat karni",
        "رقم واپس", "شکایت", "دھوکہ", "انسان سے", "بات کرنی",
    ];

    /// <summary>The customer's words that require a person, or null.</summary>
    public static string? HandoverTrigger(string? customerText)
    {
        if (string.IsNullOrWhiteSpace(customerText)) return null;
        var t = customerText.ToLowerInvariant();
        var hit = HandoverWords.FirstOrDefault(w => t.Contains(w, StringComparison.Ordinal));
        return hit is null ? null : $"The customer asked about “{hit}”.";
    }

    /// <summary>Intents the model must hand over, whatever it set.</summary>
    public static bool IntentNeedsPerson(string intent) => intent is "booking" or "payment" or "complaint" or "human";
}
