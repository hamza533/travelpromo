using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Media;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Infrastructure.Persistence.Configurations;

internal sealed class WhatsAppAccountConfiguration : IEntityTypeConfiguration<WhatsAppAccount>
{
    public void Configure(EntityTypeBuilder<WhatsAppAccount> b)
    {
        b.ToTable("WhatsAppAccounts");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.BusinessId).HasMaxLength(40);
        b.Property(x => x.WabaId).HasMaxLength(40).IsRequired();
        b.Property(x => x.PhoneNumberId).HasMaxLength(40).IsRequired();
        b.Property(x => x.DisplayPhoneNumber).HasMaxLength(40).IsRequired();
        b.Property(x => x.VerifiedName).HasMaxLength(200);
        b.Property(x => x.QualityRating).HasMaxLength(20);
        b.Property(x => x.ProtectedAccessToken).IsRequired(); // Data Protection ciphertext ("" once disconnected)
        b.Property(x => x.Mode).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.LastError).HasMaxLength(300);
        b.Property(x => x.Version).IsRowVersion();
        // One connected number per agency; earlier numbers keep their own (disconnected) record and chats.
        b.HasIndex(x => x.AgencyId).IsUnique().HasFilter("\"Status\" = 'Connected'");
        // Messages are routed by number: only one connected agency per number.
        b.HasIndex(x => x.PhoneNumberId).IsUnique().HasFilter("\"Status\" = 'Connected'");
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WhatsAppConversationConfiguration : IEntityTypeConfiguration<WhatsAppConversation>
{
    public void Configure(EntityTypeBuilder<WhatsAppConversation> b)
    {
        b.ToTable("WhatsAppConversations");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.CustomerUserId).HasMaxLength(100).IsRequired();
        b.Property(x => x.PreviousCustomerUserIds); // text[]
        b.Property(x => x.CustomerPhone).HasMaxLength(20);
        b.Property(x => x.CustomerName).HasMaxLength(120);
        b.Property(x => x.LastMessagePreview).HasMaxLength(WhatsAppConversation.MaxPreviewLength);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.AiPausedReason).HasMaxLength(200);
        b.Property(x => x.HandoverReason).HasMaxLength(200);
        b.Property(x => x.Source).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CtwaClid).HasMaxLength(200);
        b.Property(x => x.Summary).HasMaxLength(2000);
        b.Property(x => x.LeadStatus).HasConversion<string>().HasMaxLength(20);
        b.OwnsOne(x => x.Lead, lead => lead.ToJson());
        b.Property(x => x.Version).IsRowVersion();

        b.HasIndex(x => new { x.WhatsAppAccountId, x.CustomerUserId }).IsUnique();
        b.HasIndex(x => new { x.AgencyId, x.LastMessageAt });
        b.HasIndex(x => x.AssistantDueAt).HasFilter("\"AssistantDueAt\" IS NOT NULL");
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<WhatsAppAccount>().WithMany().HasForeignKey(x => x.WhatsAppAccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WhatsAppMessageConfiguration : IEntityTypeConfiguration<WhatsAppMessage>
{
    public void Configure(EntityTypeBuilder<WhatsAppMessage> b)
    {
        b.ToTable("WhatsAppMessages");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Wamid).HasMaxLength(200);
        b.Property(x => x.Direction).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Author).HasConversion<string>().HasMaxLength(12);
        b.Property(x => x.Type).HasMaxLength(30).IsRequired();
        b.Property(x => x.Text).HasMaxLength(WhatsAppMessage.MaxTextLength);
        b.Property(x => x.Transcript).HasMaxLength(WhatsAppMessage.MaxTextLength);
        b.Property(x => x.MediaId).HasMaxLength(100);
        b.Property(x => x.MediaMime).HasMaxLength(100);
        b.Property(x => x.Referral).HasColumnType("jsonb");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        b.Property(x => x.ErrorMessage).HasMaxLength(300);
        b.Property(x => x.PricingCategory).HasMaxLength(30);
        b.Property(x => x.AiMeta).HasColumnType("jsonb");

        b.HasIndex(x => x.Wamid).IsUnique().HasFilter("\"Wamid\" IS NOT NULL");
        b.HasIndex(x => new { x.ConversationId, x.SentAt });
        b.HasIndex(x => new { x.AgencyId, x.CreatedAt });
        b.HasOne<WhatsAppConversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<MediaFile>().WithMany().HasForeignKey(x => x.MediaFileId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class WhatsAppTemplateConfiguration : IEntityTypeConfiguration<WhatsAppTemplate>
{
    public void Configure(EntityTypeBuilder<WhatsAppTemplate> b)
    {
        b.ToTable("WhatsAppTemplates");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(512).IsRequired();
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(12);
        b.Property(x => x.Language).HasMaxLength(10).IsRequired();
        b.Property(x => x.Body).HasMaxLength(WhatsAppTemplate.MaxBodyLength).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        b.Property(x => x.MetaTemplateId).HasMaxLength(60);
        b.Property(x => x.RejectionReason).HasMaxLength(300);
        b.Property(x => x.Version).IsRowVersion();
        b.HasIndex(x => new { x.WhatsAppAccountId, x.Purpose }).IsUnique();
        b.HasIndex(x => x.MetaTemplateId);
        b.HasOne<Agency>().WithMany().HasForeignKey(x => x.AgencyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<WhatsAppAccount>().WithMany().HasForeignKey(x => x.WhatsAppAccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
