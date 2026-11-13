using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Insights;
using TravelApp.Domain.MetaAccounts;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Users;

namespace TravelApp.Infrastructure.Persistence.Configurations;

internal sealed class PaidAdConfiguration : IEntityTypeConfiguration<PaidAd>
{
    public void Configure(EntityTypeBuilder<PaidAd> b)
    {
        b.ToTable("PaidAds");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.MetaAdId).HasMaxLength(64).IsRequired();
        b.Property(x => x.MetaAdSetId).HasMaxLength(64);
        b.Property(x => x.MetaCampaignId).HasMaxLength(64);
        b.Property(x => x.Status).HasMaxLength(40).IsRequired();
        b.Property(x => x.DailyBudget).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3);
        b.Property(x => x.LastError).HasMaxLength(500);
        b.Property(x => x.Version).IsRowVersion();
        b.HasIndex(x => x.MetaAdId).IsUnique();
        b.HasIndex(x => x.AgencyId);
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        // Deleting a post (and its publications) removes our copy of the ad; the ad itself stays in Meta.
        b.HasOne<Publication>().WithMany().HasForeignKey(x => x.PublicationId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<MetaAccount>().WithMany().HasForeignKey(x => x.MetaAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AdChangeConfiguration : IEntityTypeConfiguration<AdChange>
{
    public void Configure(EntityTypeBuilder<AdChange> b)
    {
        b.ToTable("AdChanges");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Action).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Detail).HasMaxLength(300).IsRequired();
        b.HasIndex(x => new { x.PaidAdId, x.At });
        b.HasOne<PaidAd>().WithMany().HasForeignKey(x => x.PaidAdId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class InsightSnapshotConfiguration : IEntityTypeConfiguration<InsightSnapshot>
{
    public void Configure(EntityTypeBuilder<InsightSnapshot> b)
    {
        b.ToTable("InsightSnapshots");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(12);
        b.Property(x => x.ExternalId).HasMaxLength(128).IsRequired();
        b.Property(x => x.Spend).HasPrecision(14, 2);
        // One row per item per day (re-syncs the same day update it).
        b.HasIndex(x => new { x.PublicationId, x.Channel, x.Date }).IsUnique();
        b.HasIndex(x => new { x.AgencyId, x.Date });
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Publication>().WithMany().HasForeignKey(x => x.PublicationId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class InsightsSyncStateConfiguration : IEntityTypeConfiguration<InsightsSyncState>
{
    public void Configure(EntityTypeBuilder<InsightsSyncState> b)
    {
        b.ToTable("InsightsSyncStates");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.LastError).HasMaxLength(500);
        b.HasIndex(x => x.AgencyId).IsUnique();
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
    }
}
