using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.MetaAccounts;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Tours;
using TravelApp.Domain.Users;

namespace TravelApp.Infrastructure.Persistence.Configurations;

internal sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> b)
    {
        b.ToTable("Campaigns");
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Destination).HasMaxLength(200).IsRequired();
        b.Property(x => x.PriceFrom).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.PriceBasis).HasConversion<string>().HasMaxLength(12).HasDefaultValue(PriceBasis.PerPerson);
        b.Property(x => x.Itinerary).IsRequired();
        b.Property(x => x.Highlights); // text[]
        b.Property(x => x.TargetAudience).HasMaxLength(500);
        b.Property(x => x.SourcingMode).HasConversion<string>().HasMaxLength(20); // existing rows: 'StockOnly' (migration)
        b.Property(x => x.PinnedMediaAssetIds).HasDefaultValueSql("'{}'::uuid[]"); // uuid[]
        // text[] of format names; existing campaigns made Reels only.
        b.PrimitiveCollection(x => x.Formats).ElementType(e => e.HasConversion<string>()).HasDefaultValueSql("'{Reel}'::text[]");
        b.HasOne<Tour>().WithMany().HasForeignKey(x => x.TourId).OnDelete(DeleteBehavior.SetNull);
        b.Property(x => x.SampleIds).HasDefaultValueSql("'{}'::uuid[]"); // uuid[]
        b.Property(x => x.ReelStyle).HasConversion<string>().HasMaxLength(10).HasDefaultValue(ReelStyle.Videos);
        // Deleting the folder keeps the campaign: later rounds draw from the whole library.
        b.HasOne<TravelApp.Domain.Folders.Folder>().WithMany().HasForeignKey(x => x.SourceFolderId).OnDelete(DeleteBehavior.SetNull);
        b.Property(x => x.MusicMode).HasConversion<string>().HasMaxLength(10).HasDefaultValue(MusicMode.Auto);
        // Deleting a track keeps the campaign: its next round falls back to automatic music.
        b.HasOne<TravelApp.Domain.Media.MusicTrack>().WithMany().HasForeignKey(x => x.MusicTrackId).OnDelete(DeleteBehavior.SetNull);

        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.RevisionNotes).HasMaxLength(2000);
        b.Property(x => x.LastError).HasMaxLength(2000);

        // uint row version maps to PostgreSQL's xmin system column.
        b.Property(x => x.Version).IsRowVersion();

        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AgencyId, x.CreatedAt });
    }
}

internal sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> b)
    {
        b.ToTable("Posts");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Format).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Concept).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Headline).HasMaxLength(300).IsRequired();
        b.Property(x => x.Caption).HasMaxLength(2200).IsRequired();
        b.Property(x => x.AiScore).HasPrecision(5, 2);
        b.Property(x => x.AiRationale).HasMaxLength(2000);
        b.Property(x => x.Version).IsRowVersion();

        // Assets are a small ordered list that's always loaded with the post: a jsonb column.
        b.OwnsMany(x => x.Assets, a =>
        {
            a.ToJson();
            a.Property(x => x.Role).HasConversion<string>();
        });
        b.Navigation(x => x.Assets).UsePropertyAccessMode(PropertyAccessMode.Field);

        // Restrict: deleting a campaign must go through post deletion, which also frees the files.
        b.HasOne<Campaign>().WithMany().HasForeignKey(x => x.CampaignId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AgencyId, x.Status, x.SavedAt });
        b.HasIndex(x => new { x.CampaignId, x.GenerationRound });
        b.HasOne<TravelApp.Domain.Folders.Folder>().WithMany().HasForeignKey(x => x.FolderId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.AgencyId, x.FolderId });
    }
}

internal sealed class PublicationConfiguration : IEntityTypeConfiguration<Publication>
{
    public void Configure(EntityTypeBuilder<Publication> b)
    {
        b.ToTable("Publications");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Platforms).HasConversion<int>();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Caption).HasMaxLength(2600).IsRequired();
        b.Property(x => x.InstagramCaption).HasMaxLength(2600);
        b.Property(x => x.AdCaption).HasMaxLength(2600);
        b.Property(x => x.AdGoal).HasConversion<string>().HasMaxLength(20).HasDefaultValue(AdGoal.Reach);
        b.Property(x => x.AdCountries); // text[]
        b.Property(x => x.DailyBudget).HasPrecision(12, 2);
        b.Property(x => x.LastError).HasMaxLength(2000);
        b.Property(x => x.FacebookPostId).HasMaxLength(128);
        b.Property(x => x.InstagramMediaId).HasMaxLength(128);
        b.Property(x => x.MetaAdId).HasMaxLength(128);
        b.Property(x => x.Version).IsRowVersion();

        b.HasOne<Post>().WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<MetaAccount>().WithMany().HasForeignKey(x => x.MetaAccountId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.Status, x.ScheduledForUtc }); // scheduler: due publications
        b.HasIndex(x => new { x.AgencyId, x.ScheduledForUtc });
        b.HasIndex(x => x.PostId);
    }
}
