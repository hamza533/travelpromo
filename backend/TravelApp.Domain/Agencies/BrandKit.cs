using System.Text.RegularExpressions;
using TravelApp.Domain.Common;

namespace TravelApp.Domain.Agencies;

/// <summary>Agency branding injected into every rendered video (one per agency).</summary>
public sealed partial class BrandKit : Entity
{
    private BrandKit() { }

    public Guid AgencyId { get; private set; }
    public string? LogoUrl { get; private set; }
    /// <summary>The uploaded logo file, when the logo lives in our media storage.</summary>
    public Guid? LogoMediaFileId { get; private set; }
    public string PrimaryColor { get; private set; } = null!;
    public string SecondaryColor { get; private set; } = null!;
    public string AccentColor { get; private set; } = null!;
    /// <summary>A Google Fonts family name, loaded dynamically by the Remotion composition.</summary>
    public string FontFamily { get; private set; } = null!;
    public DateTimeOffset UpdatedAt { get; private set; }

    public static BrandKit CreateDefault(Guid agencyId, DateTimeOffset now) => new()
    {
        AgencyId = agencyId,
        PrimaryColor = "#0EA5E9",
        SecondaryColor = "#F97316",
        AccentColor = "#FFFFFF",
        FontFamily = "Montserrat",
        UpdatedAt = now,
    };

    public void Update(string primaryColor, string secondaryColor, string accentColor, string fontFamily, DateTimeOffset now)
    {
        PrimaryColor = NormalizeHex(primaryColor);
        SecondaryColor = NormalizeHex(secondaryColor);
        AccentColor = NormalizeHex(accentColor);
        FontFamily = fontFamily.Trim();
        UpdatedAt = now;
    }

    /// <summary>Points the kit at a newly uploaded logo; returns the previous upload so it can be deleted.</summary>
    public Guid? SetLogo(Guid mediaFileId, string publicUrl, DateTimeOffset now)
    {
        var previous = LogoMediaFileId;
        LogoMediaFileId = mediaFileId;
        LogoUrl = publicUrl;
        UpdatedAt = now;
        return previous;
    }

    /// <summary>Removes the logo (videos fall back to the agency name); returns the upload to delete.</summary>
    public Guid? RemoveLogo(DateTimeOffset now)
    {
        var previous = LogoMediaFileId;
        LogoMediaFileId = null;
        LogoUrl = null;
        UpdatedAt = now;
        return previous;
    }

    private static string NormalizeHex(string value)
    {
        var trimmed = value.Trim();
        if (!HexColor().IsMatch(trimmed))
            throw new DomainException($"'{value}' isn't a color. Pick one with the color picker.");
        return trimmed.ToUpperInvariant();
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();
}
