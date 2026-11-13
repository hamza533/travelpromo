using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Common;
using TravelApp.Domain.Posts;

namespace TravelApp.Domain.Tests;

public sealed class PostTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 12, 0, 0, TimeSpan.Zero);

    private static PostAsset Video() => new(PostAssetRole.Video, 0, Guid.NewGuid(), null);
    private static PostAsset Image(int order) => new(PostAssetRole.Image, order, Guid.NewGuid(), null);
    private static PostAsset Thumbnail() => new(PostAssetRole.Thumbnail, 0, Guid.NewGuid(), null);

    private static Post NewPost(PostFormat format, params PostAsset[] assets) => Post.CreateDraft(
        Guid.NewGuid(), Guid.NewGuid(), 1, format, VideoConcept.Value, " Hook ", " Caption. ",
        ["#Bali", "bali", "travel deals"], ["bali beach"], 140m, null, 20, assets, Now);

    [Fact]
    public void Drafts_are_normalized()
    {
        var post = NewPost(PostFormat.Reel, Video(), Thumbnail());

        Assert.Equal(PostStatus.Draft, post.Status);
        Assert.Equal("Hook", post.Headline);
        Assert.Equal(["Bali", "traveldeals"], post.Hashtags);
        Assert.Equal(100m, post.AiScore); // clamped
        Assert.Equal(2, post.OwnedMediaFileIds.Count());
    }

    [Fact]
    public void Assets_must_match_the_format()
    {
        Assert.Throws<DomainException>(() => NewPost(PostFormat.Reel, Image(0)));
        Assert.Throws<DomainException>(() => NewPost(PostFormat.ImagePost, Image(0), Image(1)));
        Assert.Throws<DomainException>(() => NewPost(PostFormat.Carousel, Image(0))); // needs 2+
        Assert.Throws<DomainException>(() => NewPost(PostFormat.Carousel, Enumerable.Range(0, 11).Select(Image).ToArray()));

        var carousel = NewPost(PostFormat.Carousel, Image(2), Image(0), Image(1));
        Assert.Equal([0, 1, 2], carousel.Assets.Select(a => a.Order)); // kept in slide order
    }

    [Fact]
    public void Saving_is_idempotent()
    {
        var post = NewPost(PostFormat.Reel, Video());
        post.Save(Now);
        post.Save(Now.AddHours(1));

        Assert.Equal(PostStatus.Saved, post.Status);
        Assert.Equal(Now, post.SavedAt);
    }

    [Fact]
    public void Caption_composition_appends_hashtags_except_for_stories()
    {
        Assert.Equal("Caption.\n\n#Bali #traveldeals", NewPost(PostFormat.Reel, Video()).ComposeCaption());
        Assert.Equal("Custom\n\n#Bali #traveldeals", NewPost(PostFormat.Reel, Video()).ComposeCaption("  Custom "));
        Assert.Equal(string.Empty, NewPost(PostFormat.Story, Image(0)).ComposeCaption());
    }

    [Fact]
    public void Feed_posts_need_a_caption()
    {
        var post = NewPost(PostFormat.ImagePost, Image(0));
        Assert.Throws<DomainException>(() => post.EditCopy("  ", [], Now));
    }
}
