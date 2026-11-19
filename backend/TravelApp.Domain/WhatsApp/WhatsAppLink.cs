using System.Text.RegularExpressions;

namespace TravelApp.Domain.WhatsApp;

/// <summary>
/// Tap-to-chat links (wa.me). Pure helpers: number normalisation, the pre-filled message and the URL.
/// WhatsApp wants the number in international form, digits only ("923001234567").
/// </summary>
public static partial class WhatsAppLink
{
    public const int MaxTemplateLength = 300;
    public const string DefaultTemplate = "Hi {agency}! I'm interested in {tour} ({ref}).";

    /// <summary>ISO 3166 country → international calling code, for numbers typed in local form ("0300 …").</summary>
    public static readonly IReadOnlyDictionary<string, string> CallingCodes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["PK"] = "92", ["IN"] = "91", ["BD"] = "880", ["LK"] = "94", ["NP"] = "977", ["AF"] = "93", ["IR"] = "98",
        ["AE"] = "971", ["SA"] = "966", ["QA"] = "974", ["OM"] = "968", ["KW"] = "965", ["BH"] = "973", ["JO"] = "962",
        ["EG"] = "20", ["TR"] = "90", ["MA"] = "212", ["TN"] = "216", ["KE"] = "254", ["TZ"] = "255", ["ZA"] = "27", ["NG"] = "234",
        ["GB"] = "44", ["IE"] = "353", ["FR"] = "33", ["DE"] = "49", ["IT"] = "39", ["ES"] = "34", ["PT"] = "351", ["NL"] = "31",
        ["BE"] = "32", ["CH"] = "41", ["AT"] = "43", ["SE"] = "46", ["NO"] = "47", ["DK"] = "45", ["FI"] = "358", ["PL"] = "48",
        ["GR"] = "30", ["US"] = "1", ["CA"] = "1", ["MX"] = "52", ["BR"] = "55", ["AR"] = "54", ["CL"] = "56", ["CO"] = "57",
        ["PE"] = "51", ["AU"] = "61", ["NZ"] = "64", ["SG"] = "65", ["MY"] = "60", ["ID"] = "62", ["TH"] = "66", ["VN"] = "84",
        ["PH"] = "63", ["CN"] = "86", ["HK"] = "852", ["JP"] = "81", ["KR"] = "82", ["MV"] = "960", ["UZ"] = "998", ["KZ"] = "7",
        ["RU"] = "7",
    };

    /// <summary>Digits in a national (significant) number, without the trunk 0, per country (shortest, longest).</summary>
    private static readonly IReadOnlyDictionary<string, (int Min, int Max)> NationalLengths = new Dictionary<string, (int, int)>
    {
        ["PK"] = (9, 10), ["IN"] = (10, 10), ["BD"] = (10, 10), ["LK"] = (9, 9), ["NP"] = (8, 10), ["AF"] = (9, 9), ["IR"] = (10, 10),
        ["AE"] = (8, 9), ["SA"] = (8, 9), ["QA"] = (8, 8), ["OM"] = (8, 8), ["KW"] = (8, 8), ["BH"] = (8, 8), ["JO"] = (8, 9),
        ["EG"] = (9, 10), ["TR"] = (10, 10), ["MA"] = (9, 9), ["TN"] = (8, 8), ["KE"] = (9, 9), ["TZ"] = (9, 9), ["ZA"] = (9, 9),
        ["NG"] = (8, 10), ["GB"] = (9, 10), ["IE"] = (7, 9), ["FR"] = (9, 9), ["DE"] = (6, 11), ["IT"] = (6, 11), ["ES"] = (9, 9),
        ["PT"] = (9, 9), ["NL"] = (9, 9), ["BE"] = (8, 9), ["CH"] = (9, 9), ["AT"] = (7, 13), ["SE"] = (7, 9), ["NO"] = (8, 8),
        ["DK"] = (8, 8), ["FI"] = (6, 10), ["PL"] = (9, 9), ["GR"] = (10, 10), ["US"] = (10, 10), ["CA"] = (10, 10), ["MX"] = (10, 10),
        ["BR"] = (10, 11), ["AR"] = (10, 11), ["CL"] = (9, 9), ["CO"] = (10, 10), ["PE"] = (8, 9), ["AU"] = (9, 9), ["NZ"] = (8, 10),
        ["SG"] = (8, 8), ["MY"] = (9, 10), ["ID"] = (9, 12), ["TH"] = (8, 9), ["VN"] = (9, 10), ["PH"] = (10, 10), ["CN"] = (11, 11),
        ["HK"] = (8, 8), ["JP"] = (9, 10), ["KR"] = (8, 10), ["MV"] = (7, 7), ["UZ"] = (9, 9), ["KZ"] = (10, 10), ["RU"] = (10, 10),
    };

    [GeneratedRegex(@"\(\s*ref\s+(T[0-9A-F]{5})\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex RefPattern();

    [GeneratedRegex(@"\(\s*\)")]
    private static partial Regex EmptyParens();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();

    /// <summary>
    /// "+92 300 1234567", "0092…", "0300 1234567" (with country PK) → "923001234567".
    /// Null when the number can't be made international (local form and no known country).
    /// </summary>
    public static string? Normalize(string? number, string? countryCode)
    {
        if (string.IsNullOrWhiteSpace(number)) return null;
        var raw = number.Trim();
        var digits = new string([.. raw.Where(char.IsAsciiDigit)]);
        if (digits.Length == 0) return null;

        string international;
        if (raw.StartsWith('+')) international = digits;
        else if (digits.StartsWith("00", StringComparison.Ordinal)) international = digits[2..];
        else if (countryCode is not null && CallingCodes.TryGetValue(countryCode, out var code))
        {
            var (min, max) = NationalLengths.GetValueOrDefault(countryCode.ToUpperInvariant(), (7, 12));
            bool National(int length) => length >= min && length <= max;
            if (digits.StartsWith('0')) international = code + digits.TrimStart('0');
            // Already typed with the country code but without "+" ("92300…"): the rest must be a whole
            // national number, and the digits as a whole must not be one (Indian mobiles can start with 91).
            else if (digits.StartsWith(code, StringComparison.Ordinal) && National(digits.Length - code.Length) && !National(digits.Length)) international = digits;
            else international = code + digits;
        }
        else return null;

        // E.164: at most 15 digits; real mobile numbers have at least 8.
        return international.Length is >= 8 and <= 15 && international[0] != '0' ? international : null;
    }

    /// <summary>"+923001234567": how the number is shown where links don't work (Instagram captions).</summary>
    public static string Display(string international) => $"+{international}";

    /// <summary>Fills {agency}, {tour} and {ref}; "( )" left by a missing ref code is removed.</summary>
    public static string RenderMessage(string? template, string agencyName, string? tourTitle, string? refCode)
    {
        var text = string.IsNullOrWhiteSpace(template) ? DefaultTemplate : template.Trim();
        text = text.Replace("{agency}", agencyName.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{tour}", string.IsNullOrWhiteSpace(tourTitle) ? "your tours" : tourTitle.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{ref}", refCode is null ? string.Empty : $"ref {refCode}", StringComparison.OrdinalIgnoreCase);
        text = EmptyParens().Replace(text, string.Empty);
        return Spaces().Replace(text, " ").Replace(" .", ".").Replace(" !", "!").Trim();
    }

    public static string Url(string international, string? message) =>
        string.IsNullOrWhiteSpace(message)
            ? $"https://wa.me/{international}"
            : $"https://wa.me/{international}?text={Uri.EscapeDataString(message)}";

    /// <summary>The tour ref code a pre-filled message carries, e.g. "(ref T4A21C)" → "T4A21C".</summary>
    public static string? FindRefCode(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var match = RefPattern().Match(text);
        return match.Success ? match.Groups[1].Value.ToUpperInvariant() : null;
    }
}
