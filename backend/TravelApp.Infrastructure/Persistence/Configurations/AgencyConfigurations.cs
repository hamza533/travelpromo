using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Media;
using TravelApp.Domain.MetaAccounts;
using TravelApp.Domain.Users;
using TravelApp.Infrastructure.Identity;

namespace TravelApp.Infrastructure.Persistence.Configurations;

// Domain keys are generated in code (UUIDv7), so every Id is ValueGeneratedNever. Without this EF
// treats a new child with a preset key, added through a navigation, as an existing row and UPDATEs it.

internal sealed class AgencyConfiguration : IEntityTypeConfiguration<Agency>
{
    public void Configure(EntityTypeBuilder<Agency> b)
    {
        b.ToTable("Agencies");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Tagline).HasMaxLength(150);
        b.Property(x => x.ContactPhone).HasMaxLength(40);
        b.Property(x => x.WhatsAppNumber).HasMaxLength(40);
        b.Property(x => x.Website).HasMaxLength(200);
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.City).HasMaxLength(100);
        b.Property(x => x.CountryCode).HasMaxLength(2);

        // Preferences live in the Agencies row (table splitting). Column defaults backfill existing agencies.
        b.OwnsOne(x => x.Preferences, p =>
        {
            p.Property(x => x.CaptionLanguage).HasColumnName("CaptionLanguage").HasMaxLength(40).HasDefaultValue("English");
            p.Property(x => x.ToneOfVoice).HasColumnName("ToneOfVoice").HasConversion<string>().HasMaxLength(20).HasDefaultValue(ToneOfVoice.Friendly);
            p.Property(x => x.DefaultCurrency).HasColumnName("DefaultCurrency").HasMaxLength(3).IsFixedLength().HasDefaultValue("USD");
            p.Property(x => x.TimeZone).HasColumnName("TimeZone").HasMaxLength(64).HasDefaultValue("UTC");
            p.Property(x => x.DefaultHashtags).HasColumnName("DefaultHashtags").HasDefaultValueSql("'{}'::text[]");
            p.Property(x => x.DefaultCallToAction).HasColumnName("DefaultCallToAction").HasMaxLength(40).HasDefaultValue("Book now");
            p.Property(x => x.UseEmojis).HasColumnName("UseEmojis");
            p.Property(x => x.AllowGenerativeVideo).HasColumnName("AllowGenerativeVideo");
            p.Property(x => x.MonthlyAiClipLimit).HasColumnName("MonthlyAiClipLimit").HasDefaultValue(AgencyPreferences.DefaultMonthlyAiClipLimit);
        });
        b.Navigation(x => x.Preferences).IsRequired();
    }
}

internal sealed class AgencyAiSettingsConfiguration : IEntityTypeConfiguration<AgencyAiSettings>
{
    public void Configure(EntityTypeBuilder<AgencyAiSettings> b)
    {
        b.ToTable("AgencyAiSettings");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Provider).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Model).HasMaxLength(AgencyAiSettings.MaxModelLength).IsRequired();
        b.Property(x => x.BaseUrl).HasMaxLength(300);
        b.Property(x => x.ProtectedApiKey).IsRequired(); // Data Protection ciphertext
        b.Property(x => x.KeyHint).HasMaxLength(8).IsRequired();
        b.Property(x => x.LastTestMessage).HasMaxLength(300);
        b.Property(x => x.Version).IsRowVersion();
        b.HasIndex(x => x.AgencyId).IsUnique();
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AiVideoUsageConfiguration : IEntityTypeConfiguration<AiVideoUsage>
{
    public void Configure(EntityTypeBuilder<AiVideoUsage> b)
    {
        b.ToTable("AiVideoUsages");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Version).IsRowVersion();
        b.HasIndex(x => new { x.AgencyId, x.Month }).IsUnique();
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MediaFileConfiguration : IEntityTypeConfiguration<MediaFile>
{
    public void Configure(EntityTypeBuilder<MediaFile> b)
    {
        b.ToTable("MediaFiles");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.RelativePath).HasMaxLength(400).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.RelativePath).IsUnique();
        b.HasIndex(x => x.AgencyId); // quota sums
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BrandKitConfiguration : IEntityTypeConfiguration<BrandKit>
{
    public void Configure(EntityTypeBuilder<BrandKit> b)
    {
        b.ToTable("BrandKits");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.LogoUrl).HasMaxLength(2048);
        b.Property(x => x.PrimaryColor).HasMaxLength(7).IsRequired();
        b.Property(x => x.SecondaryColor).HasMaxLength(7).IsRequired();
        b.Property(x => x.AccentColor).HasMaxLength(7).IsRequired();
        b.Property(x => x.FontFamily).HasMaxLength(100).IsRequired();
        b.HasOne<Agency>().WithOne().HasForeignKey<BrandKit>(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<MediaFile>().WithMany().HasForeignKey(x => x.LogoMediaFileId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        // Existing users each created their own agency: they become its Owner (migration default).
        b.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Email).IsUnique();
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> b)
    {
        b.ToTable("Invitations");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength().IsRequired();
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => new { x.AgencyId, x.Email });
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.InvitedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MetaConnectSessionConfiguration : IEntityTypeConfiguration<MetaConnectSession>
{
    public void Configure(EntityTypeBuilder<MetaConnectSession> b)
    {
        b.ToTable("MetaConnectSessions");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.FacebookUserId).HasMaxLength(64).IsRequired();
        b.Property(x => x.FacebookUserName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ProtectedUserToken).IsRequired();
        // The picks are small lists only ever read with the session: jsonb.
        b.OwnsMany(x => x.Pages, p => p.ToJson());
        b.OwnsMany(x => x.AdAccounts, a => a.ToJson());
        b.Navigation(x => x.Pages).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.AdAccounts).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(x => x.ExpiresAt);
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    // The Identity user's primary key is also a FK to the domain user: one credential per person.
    public void Configure(EntityTypeBuilder<ApplicationUser> b) =>
        b.HasOne<User>().WithOne().HasForeignKey<ApplicationUser>(x => x.Id).OnDelete(DeleteBehavior.Cascade);
}

internal sealed class MetaAccountConfiguration : IEntityTypeConfiguration<MetaAccount>
{
    public void Configure(EntityTypeBuilder<MetaAccount> b)
    {
        b.ToTable("MetaAccounts");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.FacebookPageId).HasMaxLength(64).IsRequired();
        b.Property(x => x.PageName).HasMaxLength(200).IsRequired();
        b.Property(x => x.InstagramBusinessAccountId).HasMaxLength(64);
        b.Property(x => x.AdAccountId).HasMaxLength(64);
        b.Property(x => x.ProtectedAccessToken).IsRequired();
        b.Property(x => x.FacebookUserId).HasMaxLength(64);
        b.Property(x => x.RevokedReason).HasMaxLength(300);
        b.HasIndex(x => x.FacebookUserId);
        b.HasIndex(x => new { x.AgencyId, x.FacebookPageId }).IsUnique();
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AgencyWhatsAppSettingsConfiguration : IEntityTypeConfiguration<AgencyWhatsAppSettings>
{
    public void Configure(EntityTypeBuilder<AgencyWhatsAppSettings> b)
    {
        b.ToTable("AgencyWhatsAppSettings");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.LinkMessageTemplate).HasMaxLength(TravelApp.Domain.WhatsApp.WhatsAppLink.MaxTemplateLength).IsRequired();
        b.Property(x => x.AdGreeting).HasMaxLength(AgencyWhatsAppSettings.MaxGreetingLength);
        b.Property(x => x.AssistantMode).HasConversion<string>().HasMaxLength(10).HasDefaultValue(AssistantMode.Off);
        b.Property(x => x.VoiceNotesEnabled).HasDefaultValue(true);
        b.Property(x => x.KnowledgeText).HasMaxLength(AgencyWhatsAppSettings.MaxKnowledgeLength);
        b.Property(x => x.HandoverMessage).HasMaxLength(AgencyWhatsAppSettings.MaxMessageLength);
        b.Property(x => x.AfterHoursMessage).HasMaxLength(AgencyWhatsAppSettings.MaxMessageLength);
        b.Property(x => x.MaxAiRepliesBeforeHandover).HasDefaultValue(8);
        b.Property(x => x.NotifyByEmailOnHandover).HasDefaultValue(true);
        b.Property(x => x.OpenDays).HasDefaultValue(0b0111_1111);
        b.Property(x => x.FollowUpsEnabled).HasDefaultValue(false);
        b.Property(x => x.Version).IsRowVersion();
        b.HasIndex(x => x.AgencyId).IsUnique();
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
    }
}
