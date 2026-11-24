using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelApp.Domain.AccessKeys;
using TravelApp.Domain.Agencies;

namespace TravelApp.Infrastructure.Persistence.Configurations;

internal sealed class AccessKeyConfiguration : IEntityTypeConfiguration<AccessKey>
{
    public void Configure(EntityTypeBuilder<AccessKey> b)
    {
        b.ToTable("AccessKeys");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(AccessKey.MaxNameLength).IsRequired();
        b.Property(x => x.Prefix).HasMaxLength(20).IsRequired();
        b.Property(x => x.SecretHash).HasMaxLength(64).IsFixedLength().IsRequired();
        b.Property(x => x.Scopes).HasConversion<int>();
        b.HasIndex(x => x.SecretHash).IsUnique();
        b.HasIndex(x => new { x.AgencyId, x.UserId });
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AccessKeyActivityConfiguration : IEntityTypeConfiguration<AccessKeyActivity>
{
    public void Configure(EntityTypeBuilder<AccessKeyActivity> b)
    {
        b.ToTable("AccessKeyActivities");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Action).HasMaxLength(AccessKeyActivity.MaxActionLength).IsRequired();
        b.HasIndex(x => new { x.AgencyId, x.At });
        b.HasOne<AccessKey>().WithMany().HasForeignKey(x => x.AccessKeyId).OnDelete(DeleteBehavior.Cascade);
    }
}
