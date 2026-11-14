using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Common;
using TravelApp.Domain.Folders;
using TravelApp.Domain.Media;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Samples;
using TravelApp.Domain.Tours;
using Xunit;

namespace TravelApp.Domain.Tests;

/// <summary>Folders, agency music and sample posts.</summary>
public sealed class OrganizeAndStyleTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 8, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Folder_names_are_trimmed_and_must_fit()
    {
        var folder = Folder.Create(Guid.NewGuid(), FolderSection.Media, "  Hunza   2027 ", Now);
        Assert.Equal("Hunza 2027", folder.Name);
        Assert.Throws<DomainException>(() => folder.Rename("   ", Now));
        Assert.Throws<DomainException>(() => Folder.Create(Guid.NewGuid(), FolderSection.Tours, new string('x', Folder.MaxNameLength + 1), Now));
    }

    [Fact]
    public void Moving_to_a_folder_keeps_the_last_updated_time()
    {
        var tour = Tour.Create(Guid.NewGuid(), "Hunza", "Hunza", 5, 500, "USD", "Day 1 Karimabad. Day 2 Attabad.", [], null, Now);
        var folderId = Guid.NewGuid();
        tour.MoveToFolder(folderId);
        Assert.Equal(folderId, tour.FolderId);
        Assert.Equal(Now, tour.UpdatedAt);
        tour.MoveToFolder(null);
        Assert.Null(tour.FolderId);
    }

    [Fact]
    public void Music_tracks_need_a_name_and_a_mood()
    {
        var track = MusicTrack.Create(Guid.NewGuid(), " Sunset ", MusicMood.Chill, Guid.NewGuid(), Now);
        Assert.Equal("Sunset", track.Title);
        Assert.Throws<DomainException>(() => track.Edit("", MusicMood.Epic, Now));
        Assert.Throws<DomainException>(() => track.Edit("Ok", (MusicMood)99, Now));
    }

    [Fact]
    public void A_campaign_choosing_a_track_must_name_it()
    {
        Assert.Throws<DomainException>(() => Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza", 5, 500, "USD", "Day 1", [], null, Now,
            musicMode: MusicMode.Track));
        var trackId = Guid.NewGuid();
        var chosen = Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza", 5, 500, "USD", "Day 1", [], null, Now,
            musicMode: MusicMode.Track, musicTrackId: trackId);
        Assert.Equal(trackId, chosen.MusicTrackId);
        var silent = Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza", 5, 500, "USD", "Day 1", [], null, Now,
            musicMode: MusicMode.None, musicTrackId: trackId);
        Assert.Null(silent.MusicTrackId); // a track only counts in Track mode
    }

    [Fact]
    public void Reels_default_to_video_clips_and_keep_the_chosen_folder()
    {
        var plain = Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza", 5, 500, "USD", "Day 1", [], null, Now);
        Assert.Equal(ReelStyle.Videos, plain.ReelStyle);
        Assert.Null(plain.SourceFolderId);

        var folderId = Guid.NewGuid();
        var photos = Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza", 5, 500, "USD", "Day 1", [], null, Now,
            reelStyle: ReelStyle.Photos, sourceFolderId: folderId);
        Assert.Equal(ReelStyle.Photos, photos.ReelStyle);
        Assert.Equal(folderId, photos.SourceFolderId);

        Assert.Throws<DomainException>(() => Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza", 5, 500, "USD", "Day 1", [], null, Now,
            reelStyle: (ReelStyle)9));
    }

    [Fact]
    public void Samples_have_the_right_number_of_files_per_format()
    {
        var agency = Guid.NewGuid();
        Assert.Throws<DomainException>(() => SamplePost.Create(agency, SampleScope.Agency, PostFormat.Carousel, [Guid.NewGuid()], null, Now));
        Assert.Throws<DomainException>(() => SamplePost.Create(agency, SampleScope.Agency, PostFormat.Reel, [Guid.NewGuid(), Guid.NewGuid()], null, Now));
        var carousel = SamplePost.Create(agency, SampleScope.Agency, PostFormat.Carousel, [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()], " Caption ", Now);
        Assert.Equal(SampleStatus.Analyzing, carousel.Status);
        Assert.Equal("Caption", carousel.ExampleCaption);
    }

    [Fact]
    public void A_sample_becomes_ready_with_style_notes_and_can_be_retried_after_failing()
    {
        var sample = SamplePost.Create(Guid.NewGuid(), SampleScope.Agency, PostFormat.Reel, [Guid.NewGuid()], null, Now);
        sample.FailAnalysis("renderer timeout", Now);
        Assert.Equal(SampleStatus.Failed, sample.Status);
        sample.RetryAnalysis(Now);
        Assert.Equal(SampleStatus.Analyzing, sample.Status);
        Assert.Throws<DomainException>(() => sample.CompleteAnalysis("  ", SamplePace.Fast, SampleTextDensity.Minimal, "upbeat", Now));
        sample.CompleteAnalysis("Short punchy hooks.", SamplePace.Fast, SampleTextDensity.Minimal, "Upbeat", Now);
        Assert.Equal(SampleStatus.Ready, sample.Status);
        Assert.Equal("upbeat", sample.MusicMood);
        Assert.Null(sample.Error);
    }

    [Fact]
    public void Only_campaign_samples_attach_to_one_campaign()
    {
        var agencySample = SamplePost.Create(Guid.NewGuid(), SampleScope.Agency, PostFormat.Story, [Guid.NewGuid()], null, Now);
        Assert.Throws<DomainException>(() => agencySample.AttachTo(Guid.NewGuid(), Now));

        var own = SamplePost.Create(Guid.NewGuid(), SampleScope.Campaign, PostFormat.Story, [Guid.NewGuid()], null, Now);
        var campaignId = Guid.NewGuid();
        own.AttachTo(campaignId, Now);
        own.AttachTo(campaignId, Now); // idempotent
        Assert.Throws<DomainException>(() => own.AttachTo(Guid.NewGuid(), Now));
    }
}
