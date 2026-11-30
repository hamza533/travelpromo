namespace TravelApp.Infrastructure.Background;

/// <summary>
/// Pace of the API's background checks (scheduled posts, insights, the WhatsApp assistant). Quiet mode is
/// for demo servers on a free serverless database (Neon sleeps after 5 idle minutes): checks then run at
/// most every <see cref="QuietIntervalMinutes"/>, so the database can sleep between demos. A scheduled
/// post may go out up to that much late.
/// </summary>
public sealed class BackgroundOptions
{
    public const string SectionName = "Background";

    public bool QuietMode { get; init; }
    public int QuietIntervalMinutes { get; init; } = 30;

    /// <summary>The interval to use: the normal one, or the quiet one when that is longer.</summary>
    public TimeSpan Pace(TimeSpan normal) =>
        QuietMode && normal < TimeSpan.FromMinutes(QuietIntervalMinutes) ? TimeSpan.FromMinutes(QuietIntervalMinutes) : normal;
}
