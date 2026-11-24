using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Common;
using TravelApp.Domain.Posts;

namespace TravelApp.Domain.Tests;

/// <summary>Posts a connected tool (Claude, Cursor, Codex…) wrote and sent ready-made.</summary>
public sealed class SuppliedCopyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    private static SuppliedPost Post(PostFormat format, int media = 1, string caption = "Five days up north.", IReadOnlyList<SuppliedSlide>? slides = null,
        string? cta = null, IReadOnlyList<string>? lines = null, IReadOnlyList<string>? bullets = null, string? mood = null) =>
        new(format, VideoConcept.Adventure, " Spring in the valley ", caption, ["#hunza", " travel ", "hunza"], cta ?? "",
            lines ?? [], bullets ?? [], slides ?? [], [.. Enumerable.Range(0, media).Select(_ => Guid.NewGuid())], mood);

    private static readonly SuppliedSlide[] TwoCards = [new("cover", "Up north", null), new("Offer", "Book now", "Small groups")];

    [Fact]
    public void Posts_fill_the_three_slots_of_each_format_in_order()
    {
        var posts = SuppliedCopy.Normalize([Post(PostFormat.Story), Post(PostFormat.Reel), Post(PostFormat.Story), Post(PostFormat.Story)], "Book now");

        Assert.Equal([VideoConcept.Adventure, VideoConcept.Adventure, VideoConcept.Luxury, VideoConcept.Value], posts.Select(p => p.Concept));
        Assert.Throws<DomainException>(() => SuppliedCopy.Normalize(Enumerable.Repeat(Post(PostFormat.Story), 4), "Book now"));
    }

    [Fact]
    public void Text_is_cleaned_and_the_agency_call_to_action_fills_in()
    {
        var post = SuppliedCopy.Normalize([Post(PostFormat.ImagePost, bullets: [" Local guides ", ""])], " Book now ").Single();

        Assert.Equal("Spring in the valley", post.Headline);
        Assert.Equal(["hunza", "travel"], post.Hashtags);
        Assert.Equal("Book now", post.CallToAction);
        Assert.Equal(["Local guides"], post.Bullets);
    }

    [Fact]
    public void Stories_drop_the_caption_and_other_formats_need_one()
    {
        Assert.Equal("", SuppliedCopy.Normalize([Post(PostFormat.Story)], "Book").Single().Caption);
        Assert.Throws<DomainException>(() => SuppliedCopy.Normalize([Post(PostFormat.Reel, caption: " ")], "Book"));
    }

    [Theory]
    [InlineData(PostFormat.Reel, 0, false)]
    [InlineData(PostFormat.Reel, 8, true)]
    [InlineData(PostFormat.Reel, 9, false)]
    [InlineData(PostFormat.ImagePost, 3, true)]
    [InlineData(PostFormat.ImagePost, 4, false)]
    [InlineData(PostFormat.Story, 1, true)]
    public void Each_format_shows_a_limited_number_of_photos_or_clips(PostFormat format, int media, bool ok)
    {
        var post = Post(format, media);
        if (ok) Assert.Single(SuppliedCopy.Normalize([post], "Book"));
        else Assert.Throws<DomainException>(() => SuppliedCopy.Normalize([post], "Book"));
    }

    [Fact]
    public void Carousels_need_two_to_ten_known_cards()
    {
        var ok = SuppliedCopy.Normalize([Post(PostFormat.Carousel, slides: TwoCards)], "Book").Single();
        Assert.Equal(["cover", "offer"], ok.Slides.Select(s => s.Kind));

        Assert.Throws<DomainException>(() => SuppliedCopy.Normalize([Post(PostFormat.Carousel, slides: [TwoCards[0]])], "Book"));
        Assert.Throws<DomainException>(() => SuppliedCopy.Normalize([Post(PostFormat.Carousel, slides: [TwoCards[0], new("poll", "x", null)])], "Book"));
        // Cards only belong to carousels.
        Assert.Empty(SuppliedCopy.Normalize([Post(PostFormat.ImagePost, slides: TwoCards)], "Book").Single().Slides);
    }

    [Fact]
    public void Reels_keep_their_lines_and_a_known_music_mood()
    {
        var reel = SuppliedCopy.Normalize([Post(PostFormat.Reel, 3, lines: ["Turquoise lakes", " "], mood: "Cinematic")], "Book").Single();
        Assert.Equal(["Turquoise lakes"], reel.ReelLines);
        Assert.Equal("cinematic", reel.MusicMood);
        Assert.Throws<DomainException>(() => SuppliedCopy.Normalize([Post(PostFormat.Reel, mood: "jazz")], "Book"));
        Assert.Throws<DomainException>(() => SuppliedCopy.Normalize([Post(PostFormat.Reel, lines: [.. Enumerable.Repeat("x", 9)])], "Book"));
    }

    [Fact]
    public void At_least_one_and_at_most_twelve_posts()
    {
        Assert.Throws<DomainException>(() => SuppliedCopy.Normalize([], "Book"));
        var thirteen = Enum.GetValues<PostFormat>().SelectMany(f => Enumerable.Repeat(Post(f), 3)).Append(Post(PostFormat.Reel));
        Assert.Throws<DomainException>(() => SuppliedCopy.Normalize(thirteen, "Book"));
    }

    private static Campaign NewCampaign() =>
        Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza, Pakistan", 5, 85000, "PKR", "Day 1…", [], null, Now);

    [Fact]
    public void A_campaign_takes_the_posts_formats_and_media_from_the_tool()
    {
        var campaign = NewCampaign();
        var story = Post(PostFormat.Story);
        var reel = Post(PostFormat.Reel, 2);

        campaign.UseSuppliedCopy("  Claude  ", [story, reel], "Book now");

        Assert.Equal(CopySource.Supplied, campaign.CopySource);
        Assert.Equal("Claude", campaign.CopyToolName);
        Assert.Equal([PostFormat.Reel, PostFormat.Story], campaign.Formats);
        Assert.Equal(SourcingMode.UserOnly, campaign.SourcingMode);
        Assert.Equal(story.MediaAssetIds.Concat(reel.MediaAssetIds).ToHashSet(), campaign.PinnedMediaAssetIds.ToHashSet());
    }

    [Fact]
    public void Ready_made_posts_only_before_the_first_round()
    {
        var campaign = NewCampaign();
        campaign.StartGeneration(Now);
        Assert.Throws<DomainException>(() => campaign.UseSuppliedCopy("Claude", [Post(PostFormat.Story)], "Book"));
    }

    [Fact]
    public void Asking_for_changes_hands_the_campaign_to_the_ai_and_a_retry_keeps_the_tools_posts()
    {
        var campaign = NewCampaign();
        campaign.UseSuppliedCopy("Claude", [Post(PostFormat.Story)], "Book");
        campaign.StartGeneration(Now);
        campaign.MarkGenerationFailed(1, "renderer down", Now);

        campaign.RetryGeneration(Now);
        Assert.Equal(CopySource.Supplied, campaign.CopySource);

        campaign.CompleteRound(2, Now);
        campaign.RequestRevision("Shorter hooks", Now);
        Assert.Equal(CopySource.Generated, campaign.CopySource);
        Assert.Equal(SourcingMode.HybridBlend, campaign.SourcingMode); // the tool's media first, stock fills gaps
    }

    [Fact]
    public void Posts_record_which_tool_wrote_them()
    {
        PostAsset[] image = [new(PostAssetRole.Image, 0, Guid.NewGuid(), null)];
        var fromTool = Domain.Posts.Post.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), 1, PostFormat.Story, VideoConcept.Adventure,
            "Spring", "", [], [], 0, null, null, image, Now, connectedToolName: "Claude");
        var fromAi = Domain.Posts.Post.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), 1, PostFormat.Story, VideoConcept.Adventure,
            "Spring", "", [], [], 80, "Strong hook", null, image, Now);

        Assert.Equal((PostOrigin.ConnectedTool, "Claude"), (fromTool.Origin, fromTool.OriginToolName));
        Assert.Equal((PostOrigin.Generated, (string?)null), (fromAi.Origin, fromAi.OriginToolName));
    }
}
