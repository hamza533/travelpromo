using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Folders;
using TravelApp.Domain.Media;
using TravelApp.Domain.Tours;

namespace TravelApp.Infrastructure.Persistence.Configurations;

internal sealed class TourConfiguration : IEntityTypeConfiguration<Tour>
{
    public void Configure(EntityTypeBuilder<Tour> b)
    {
        b.ToTable("Tours");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Destination).HasMaxLength(200).IsRequired();
        b.Property(x => x.PriceFrom).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.PriceBasis).HasConversion<string>().HasMaxLength(12).HasDefaultValue(PriceBasis.PerPerson);
        b.Property(x => x.Itinerary).IsRequired();
        b.Property(x => x.Highlights); // text[]
        b.Property(x => x.TargetAudience).HasMaxLength(500);
        b.Property(x => x.RefCode).HasMaxLength(8).IsRequired();
        b.Property(x => x.Inclusions); // text[]
        b.Property(x => x.Exclusions); // text[]
        b.Property(x => x.Departures).HasMaxLength(Tour.MaxDeparturesLength);
        b.Property(x => x.AssistantNotes).HasMaxLength(Tour.MaxAssistantNotesLength);
        b.HasIndex(x => new { x.AgencyId, x.RefCode }).IsUnique();
        b.Property(x => x.Version).IsRowVersion();

        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AgencyId, x.UpdatedAt });
        b.HasOne<Folder>().WithMany().HasForeignKey(x => x.FolderId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.AgencyId, x.FolderId });
    }
}

internal sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> b)
    {
        b.ToTable("MediaAssets");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.Tags);    // text[]
        b.Property(x => x.AiTags);  // text[]
        b.Property(x => x.AiDescription).HasMaxLength(500);
        // real[]: similarity is computed by the generation workflow over a bounded candidate set,
        // so no vector index (and no pgvector extension) is needed.
        b.Property(x => x.Embedding);
        b.Property(x => x.ProcessingError).HasMaxLength(1000);
        b.Property(x => x.Version).IsRowVersion();

        // Restrict: an asset owns its files; deleting goes through the asset so files leave disk too.
        b.HasOne<MediaFile>().WithMany().HasForeignKey(x => x.FileId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MediaFile>().WithMany().HasForeignKey(x => x.PosterFileId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AgencyId, x.Status, x.CreatedAt });
        b.HasOne<Folder>().WithMany().HasForeignKey(x => x.FolderId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.AgencyId, x.FolderId });
    }
}

internal sealed class MusicTrackConfiguration : IEntityTypeConfiguration<MusicTrack>
{
    public void Configure(EntityTypeBuilder<MusicTrack> b)
    {
        b.ToTable("MusicTracks");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Title).HasMaxLength(MusicTrack.MaxTitleLength).IsRequired();
        b.Property(x => x.Mood).HasConversion<string>().HasMaxLength(12);
        b.Property(x => x.Version).IsRowVersion();

        // Restrict: the track owns its file; deleting goes through the track so the file leaves disk too.
        b.HasOne<MediaFile>().WithMany().HasForeignKey(x => x.FileId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AgencyId, x.CreatedAt });
    }
}

internal sealed class FolderConfiguration : IEntityTypeConfiguration<Folder>
{
    public void Configure(EntityTypeBuilder<Folder> b)
    {
        b.ToTable("Folders");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Section).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Name).HasMaxLength(Folder.MaxNameLength).IsRequired();
        b.Property(x => x.Version).IsRowVersion();

        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        // Names are unique per section; the slice also rejects names differing only in case.
        b.HasIndex(x => new { x.AgencyId, x.Section, x.Name }).IsUnique();
    }
}

internal sealed class SamplePostConfiguration : IEntityTypeConfiguration<TravelApp.Domain.Samples.SamplePost>
{
    public void Configure(EntityTypeBuilder<TravelApp.Domain.Samples.SamplePost> b)
    {
        b.ToTable("SamplePosts");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Scope).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Format).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        b.Property(x => x.Pace).HasConversion<string>().HasMaxLength(8);
        b.Property(x => x.TextDensity).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.MusicMood).HasMaxLength(12);
        b.Property(x => x.FileIds); // uuid[]
        b.Property(x => x.ExampleCaption).HasMaxLength(TravelApp.Domain.Samples.SamplePost.MaxCaptionLength);
        b.Property(x => x.StyleNotes).HasMaxLength(TravelApp.Domain.Samples.SamplePost.MaxStyleNotesLength);
        b.Property(x => x.Error).HasMaxLength(1000);
        b.Property(x => x.Version).IsRowVersion();

        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        // A campaign's own samples go with it.
        b.HasOne<TravelApp.Domain.Campaigns.Campaign>().WithMany().HasForeignKey(x => x.CampaignId).OnDelete(DeleteBehavior.Cascade);
        // One agency sample per format.
        b.HasIndex(x => new { x.AgencyId, x.Format }).IsUnique().HasFilter("\"Scope\" = 'Agency'");
        b.HasIndex(x => new { x.AgencyId, x.Scope, x.CreatedAt });
    }
}
