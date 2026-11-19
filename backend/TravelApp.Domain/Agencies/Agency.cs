using TravelApp.Domain.Common;

namespace TravelApp.Domain.Agencies;

/// <summary>A tour/travel organizer company — the tenant boundary for all other data.</summary>
public sealed class Agency : Entity
{
    private Agency() { }

    public string Name { get; private set; } = null!;
    public string? Tagline { get; private set; }
    /// <summary>Contact details printed on posts and videos (all optional).</summary>
    public string? ContactPhone { get; private set; }
    public string? WhatsAppNumber { get; private set; }
    public string? Website { get; private set; }
    public string? Email { get; private set; }
    public string? City { get; private set; }
    /// <summary>ISO 3166 code ("PK"): turns local numbers ("0300 …") into international ones for WhatsApp links.</summary>
    public string? CountryCode { get; private set; }

    public AgencyPreferences Preferences { get; private set; } = null!;

    /// <summary>Per-agency storage override (plans/admin); null means the platform default.</summary>
    public long? StorageQuotaBytes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Agency Create(string name, DateTimeOffset now) => new()
    {
        Name = name.Trim(),
        Preferences = AgencyPreferences.CreateDefault(),
        CreatedAt = now,
        UpdatedAt = now,
    };

    public void UpdateProfile(
        string name,
        string? tagline,
        string? contactPhone,
        string? whatsAppNumber,
        string? website,
        string? email,
        string? city,
        DateTimeOffset now,
        string? countryCode = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("The agency name is required.");
        var country = Clean(countryCode)?.ToUpperInvariant();
        if (country is not null && (country.Length != 2 || !country.All(char.IsAsciiLetterUpper)))
            throw new DomainException("Choose the agency's country.");

        Name = name.Trim();
        Tagline = Clean(tagline);
        ContactPhone = Clean(contactPhone);
        WhatsAppNumber = Clean(whatsAppNumber);
        Website = Clean(website);
        Email = Clean(email)?.ToLowerInvariant();
        City = Clean(city);
        CountryCode = country;
        UpdatedAt = now;
    }

    public void Touch(DateTimeOffset now) => UpdatedAt = now;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
