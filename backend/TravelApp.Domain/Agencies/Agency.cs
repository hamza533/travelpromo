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
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("The agency name is required.");

        Name = name.Trim();
        Tagline = Clean(tagline);
        ContactPhone = Clean(contactPhone);
        WhatsAppNumber = Clean(whatsAppNumber);
        Website = Clean(website);
        Email = Clean(email)?.ToLowerInvariant();
        City = Clean(city);
        UpdatedAt = now;
    }

    public void Touch(DateTimeOffset now) => UpdatedAt = now;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
