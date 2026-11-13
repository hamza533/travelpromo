using TravelApp.Domain.Common;
using TravelApp.Domain.Media;
using TravelApp.Domain.Tours;

namespace TravelApp.Domain.Tests;

public sealed class MediaAssetTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 12, 0, 0, TimeSpan.Zero);

    private static MediaAsset Video(Guid? fileId = null) =>
        MediaAsset.Upload(Guid.NewGuid(), MediaAssetType.Video, fileId ?? Guid.NewGuid(), "IMG_2041.MOV", null, ["#Hunza", "hunza", " Lake  View "], Now);

    [Fact]
    public void Uploads_start_processing_with_a_title_from_the_file_name_and_clean_tags()
    {
        var asset = Video();
        Assert.Equal(MediaAssetStatus.Processing, asset.Status);
        Assert.Equal("IMG_2041", asset.Title);
        Assert.Equal(["hunza", "lake view"], asset.Tags);
        Assert.False(asset.IsReady);
    }

    [Fact]
    public void Completing_with_a_normalized_copy_hands_back_the_original_to_delete()
    {
        var original = Guid.NewGuid();
        var asset = Video(original);
        var normalized = Guid.NewGuid();

        var replaced = asset.CompleteProcessing(normalized, Guid.NewGuid(), 1080, 1920, 12.5, Now);

        Assert.Equal(original, replaced);
        Assert.Equal(normalized, asset.FileId);
        Assert.True(asset.IsReady);
        Assert.True(asset.IsPortrait);
        Assert.Equal(12.5, asset.DurationSeconds);
        Assert.Throws<DomainException>(() => asset.CompleteProcessing(null, null, 10, 10, null, Now)); // only once
    }

    [Fact]
    public void Photos_keep_their_file_and_have_no_duration()
    {
        var file = Guid.NewGuid();
        var photo = MediaAsset.Upload(Guid.NewGuid(), MediaAssetType.Photo, file, "deosai.jpg", "Deosai", [], Now);
        Assert.Null(photo.CompleteProcessing(null, null, 4000, 3000, 3, Now));
        Assert.Equal(file, photo.FileId);
        Assert.Null(photo.DurationSeconds);
        Assert.False(photo.IsPortrait);
    }

    [Fact]
    public void Failed_processing_can_be_retried()
    {
        var asset = Video();
        asset.FailProcessing("ffmpeg: invalid data", Now);
        Assert.Equal(MediaAssetStatus.Failed, asset.Status);

        asset.RetryProcessing(Now);
        Assert.Equal(MediaAssetStatus.Processing, asset.Status);
        Assert.Null(asset.ProcessingError);
        Assert.Throws<DomainException>(() => asset.RetryProcessing(Now));
    }

    [Fact]
    public void Ai_analysis_merges_after_user_tags_and_checks_the_embedding_size()
    {
        var asset = Video();
        asset.ApplyAiAnalysis(["Lake", "mountains", "hunza"], "A turquoise lake below snowy peaks.", new float[MediaAsset.EmbeddingDimensions], Now);
        Assert.Equal(["hunza", "lake view", "lake", "mountains"], asset.AllTags);
        Assert.Throws<DomainException>(() => asset.ApplyAiAnalysis([], null, new float[3], Now));
    }

    [Fact]
    public void Tags_are_capped()
    {
        var tags = Enumerable.Range(0, 40).Select(i => $"tag {i}").Append(new string('x', 80));
        var normalized = MediaAsset.NormalizeTags(tags);
        Assert.Equal(MediaAsset.MaxTags, normalized.Count);
        Assert.All(normalized, t => Assert.True(t.Length <= MediaAsset.MaxTagLength));
    }

    [Fact]
    public void Tours_validate_and_normalize()
    {
        var tour = Tour.Create(Guid.NewGuid(), " Skardu ", "Skardu, Pakistan", 4, 38000, "pkr", "Day 1…", ["Deosai", " "], " ", Now);
        Assert.Equal("Skardu", tour.Title);
        Assert.Equal("PKR", tour.Currency);
        Assert.Equal(["Deosai"], tour.Highlights);
        Assert.Null(tour.TargetAudience);
        Assert.Throws<DomainException>(() => tour.Update("x", "y", 0, 10, "USD", "i", [], null, Now));
    }
}
