using TravelApp.Domain.Agencies;
using TravelApp.Domain.Common;

namespace TravelApp.Domain.Tests;

public sealed class AgencyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void New_agencies_get_default_preferences()
    {
        var prefs = Agency.Create("Sunrise Tours", Now).Preferences;

        Assert.Equal("English", prefs.CaptionLanguage);
        Assert.Equal(ToneOfVoice.Friendly, prefs.ToneOfVoice);
        Assert.Equal("UTC", prefs.TimeZone);
        Assert.False(prefs.AllowGenerativeVideo);
        Assert.Empty(prefs.DefaultHashtags);
    }

    [Fact]
    public void Profile_update_trims_and_drops_empty_values()
    {
        var agency = Agency.Create("Sunrise Tours", Now);

        agency.UpdateProfile("  Sunrise Travel  ", "   ", " +92 300 1234567 ", null, "https://sunrise.pk", " Bookings@Sunrise.PK ", "Lahore", Now);

        Assert.Equal("Sunrise Travel", agency.Name);
        Assert.Null(agency.Tagline);
        Assert.Equal("+92 300 1234567", agency.ContactPhone);
        Assert.Equal("bookings@sunrise.pk", agency.Email);
    }

    [Fact]
    public void Agency_name_is_required()
    {
        var agency = Agency.Create("Sunrise Tours", Now);
        Assert.Throws<DomainException>(() => agency.UpdateProfile(" ", null, null, null, null, null, null, Now));
    }

    [Fact]
    public void Preferences_normalize_hashtags_and_currency()
    {
        var prefs = AgencyPreferences.CreateDefault();

        prefs.Update("Urdu", ToneOfVoice.Luxury, "pkr", "Asia/Karachi", ["#Travel", "travel", " bali trip ", "", "#"], "DM to book", true, false);

        Assert.Equal(["Travel", "balitrip"], prefs.DefaultHashtags);
        Assert.Equal("PKR", prefs.DefaultCurrency);
        Assert.Equal("Asia/Karachi", prefs.TimeZone);
    }

    [Fact]
    public void Unknown_time_zones_are_rejected()
    {
        var prefs = AgencyPreferences.CreateDefault();
        Assert.Throws<DomainException>(() =>
            prefs.Update("English", ToneOfVoice.Friendly, "USD", "Mars/Olympus_Mons", [], "Book now", false, false));
    }

    [Fact]
    public void Replacing_the_logo_hands_back_the_previous_upload()
    {
        var kit = BrandKit.CreateDefault(Guid.NewGuid(), Now);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        Assert.Null(kit.SetLogo(first, "https://api.example/media/a.png", Now));
        Assert.Equal(first, kit.SetLogo(second, "https://api.example/media/b.png", Now));
        Assert.Equal(second, kit.RemoveLogo(Now));
        Assert.Null(kit.LogoUrl);
        Assert.Null(kit.LogoMediaFileId);
    }

    [Theory]
    [InlineData("teal")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    public void Brand_colors_must_be_hex(string color)
    {
        var kit = BrandKit.CreateDefault(Guid.NewGuid(), Now);
        Assert.Throws<DomainException>(() => kit.Update(color, "#000000", "#FFFFFF", "Montserrat", Now));
    }
}
