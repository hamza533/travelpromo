using TravelApp.Domain.Agencies;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Common;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Tours;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Domain.Tests;

public sealed class WhatsAppTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("+92 300 1234567", null, "923001234567")]
    [InlineData("+92 (300) 123-4567", "GB", "923001234567")]
    [InlineData("0092 300 1234567", null, "923001234567")]
    [InlineData("0300 1234567", "PK", "923001234567")]
    [InlineData("0300-1234567", "pk", "923001234567")]
    [InlineData("923001234567", "PK", "923001234567")]
    [InlineData("3001234567", "PK", "923001234567")]
    [InlineData("050 123 4567", "AE", "971501234567")]
    public void Numbers_become_international(string input, string? country, string expected) =>
        Assert.Equal(expected, WhatsAppLink.Normalize(input, country));

    [Theory]
    [InlineData(null, "PK")]
    [InlineData("   ", "PK")]
    [InlineData("0300 1234567", null)]   // local form, country unknown
    [InlineData("0300 1234567", "ZZ")]   // country not in the list
    [InlineData("+12", null)]            // too short
    [InlineData("+1234567890123456", null)] // longer than E.164 allows
    public void Unusable_numbers_give_null(string? input, string? country) =>
        Assert.Null(WhatsAppLink.Normalize(input, country));

    [Fact]
    public void Message_fills_placeholders()
    {
        var text = WhatsAppLink.RenderMessage(WhatsAppLink.DefaultTemplate, "Sunrise Tours", "5 Days in Hunza", "T4A21C");
        Assert.Equal("Hi Sunrise Tours! I'm interested in 5 Days in Hunza (ref T4A21C).", text);
    }

    [Fact]
    public void Message_without_ref_drops_the_brackets()
    {
        var text = WhatsAppLink.RenderMessage(WhatsAppLink.DefaultTemplate, "Sunrise Tours", "5 Days in Hunza", null);
        Assert.Equal("Hi Sunrise Tours! I'm interested in 5 Days in Hunza.", text);
    }

    [Fact]
    public void Empty_template_falls_back_to_the_default() =>
        Assert.StartsWith("Hi Sunrise Tours!", WhatsAppLink.RenderMessage("  ", "Sunrise Tours", null, null));

    [Fact]
    public void Url_encodes_the_message() =>
        Assert.Equal("https://wa.me/923001234567?text=Hi%20there%21%20%28ref%20T4A21C%29",
            WhatsAppLink.Url("923001234567", "Hi there! (ref T4A21C)"));

    [Theory]
    [InlineData("Hi! I'm interested in 5 Days in Hunza (ref T4A21C).", "T4A21C")]
    [InlineData("hello (REF t4a21c)", "T4A21C")]
    [InlineData("no code here", null)]
    [InlineData(null, null)]
    public void Ref_code_is_found_in_a_prefilled_message(string? text, string? expected) =>
        Assert.Equal(expected, WhatsAppLink.FindRefCode(text));

    [Fact]
    public void Ref_codes_round_trip_through_the_message()
    {
        var tour = Tour.Create(Guid.NewGuid(), "5 Days in Hunza", "Hunza", 5, 85000m, "PKR", "Day 1 …", [], null, Now);
        Assert.Matches("^T[0-9A-F]{5}$", tour.RefCode);
        Assert.Equal(Tour.RefCodeFor(tour.Id), tour.RefCode);
        var message = WhatsAppLink.RenderMessage(null, "Sunrise Tours", tour.Title, tour.RefCode);
        Assert.Equal(tour.RefCode, WhatsAppLink.FindRefCode(message));
    }

    [Fact]
    public void Ref_code_matches_the_database_backfill()
    {
        // PostgreSQL: 'T' || upper(substr(md5('00000000-0000-0000-0000-000000000000'), 1, 5)) = 'T9F89C'
        Assert.Equal("T9F89C", Tour.RefCodeFor(Guid.Empty));
    }

    [Fact]
    public void Contact_line_sits_between_caption_and_hashtags()
    {
        var post = Post.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), 1, PostFormat.ImagePost, VideoConcept.Value, "Hook", "Caption.",
            ["hunza"], [], 90m, null, 20, [new PostAsset(PostAssetRole.Image, 0, Guid.NewGuid(), null)], Now);

        Assert.Equal("Caption.\n\nWhatsApp us: +923001234567\n\n#hunza", post.ComposeCaption(null, "WhatsApp us: +923001234567"));
        Assert.Equal("Caption.\n\n#hunza", post.ComposeCaption());
    }

    [Fact]
    public void Stories_never_get_a_caption()
    {
        var story = Post.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), 1, PostFormat.Story, VideoConcept.Value, "Hook", "Caption.",
            [], [], 90m, null, 20, [new PostAsset(PostAssetRole.Image, 0, Guid.NewGuid(), null)], Now);
        Assert.Equal(string.Empty, story.ComposeCaption(null, "WhatsApp us: +923001234567"));
    }

    [Fact]
    public void Settings_default_to_links_off_and_status_sharing_on()
    {
        var settings = AgencyWhatsAppSettings.CreateDefault(Guid.NewGuid(), Now);
        Assert.False(settings.LinksEnabled);
        Assert.True(settings.StatusShareEnabled);
        Assert.Equal(WhatsAppLink.DefaultTemplate, settings.LinkMessageTemplate);
    }

    [Fact]
    public void Settings_reject_a_template_that_is_too_long()
    {
        var settings = AgencyWhatsAppSettings.CreateDefault(Guid.NewGuid(), Now);
        Assert.Throws<DomainException>(() => settings.UpdateLinks(true, new string('x', WhatsAppLink.MaxTemplateLength + 1), true, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Agency_country_must_be_a_two_letter_code()
    {
        var agency = Agency.Create("Sunrise Tours", Now);
        agency.UpdateProfile("Sunrise Tours", null, null, "0300 1234567", null, null, null, Now, "pk");
        Assert.Equal("PK", agency.CountryCode);
        Assert.Throws<DomainException>(() => agency.UpdateProfile("Sunrise Tours", null, null, null, null, null, null, Now, "Pakistan"));
    }

    [Fact]
    public void Instagram_caption_is_only_kept_when_it_differs()
    {
        var same = Publication.Schedule(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PublishPlatforms.Instagram, "Text", false, null, Now, Now, "Text");
        var different = Publication.Schedule(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PublishPlatforms.Instagram, "Text", false, null, Now, Now, "Other");
        Assert.Null(same.InstagramCaption);
        Assert.Equal("Other", different.InstagramCaption);
    }

    [Fact]
    public void Chat_ad_settings_keep_a_greeting_or_fall_back_to_the_default()
    {
        var settings = AgencyWhatsAppSettings.CreateDefault(Guid.NewGuid(), Now);
        Assert.False(settings.ClickToChatAdsEnabled);
        Assert.Equal(AgencyWhatsAppSettings.DefaultAdGreeting, settings.GreetingOrDefault);

        settings.UpdateChatAds(true, "  Hello!  ", Guid.NewGuid(), Now);
        Assert.True(settings.ClickToChatAdsEnabled);
        Assert.Equal("Hello!", settings.GreetingOrDefault);

        settings.UpdateChatAds(true, "", Guid.NewGuid(), Now);
        Assert.Equal(AgencyWhatsAppSettings.DefaultAdGreeting, settings.GreetingOrDefault);
        Assert.Throws<DomainException>(() => settings.UpdateChatAds(true, new string('x', AgencyWhatsAppSettings.MaxGreetingLength + 1), Guid.NewGuid(), Now));
    }

    [Fact]
    public void Ads_keep_their_goal_countries_and_text()
    {
        var ad = Publication.Schedule(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PublishPlatforms.None, "Text + link", true, 5m, Now, Now,
            adGoal: AdGoal.WhatsAppChats, adCountries: ["pk", "AE", "PK"], adCaption: "Text");
        Assert.Equal(AdGoal.WhatsAppChats, ad.AdGoal);
        Assert.Equal(["PK", "AE"], ad.AdCountries);
        Assert.Equal("Text", ad.AdCaption);
    }

    [Fact]
    public void Organic_posts_carry_no_ad_settings()
    {
        var post = Publication.Schedule(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PublishPlatforms.Facebook, "Text", false, null, Now, Now,
            adGoal: AdGoal.WhatsAppChats, adCountries: ["PK"], adCaption: "Other");
        Assert.Equal(AdGoal.Reach, post.AdGoal);
        Assert.Empty(post.AdCountries);
        Assert.Null(post.AdCaption);
    }

    [Fact]
    public void Ad_countries_must_be_codes()
    {
        Assert.Throws<DomainException>(() => Publication.Schedule(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PublishPlatforms.None, "Text", true, 5m, Now, Now,
            adCountries: ["Pakistan"]));
    }
}
