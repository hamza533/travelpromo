using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Insights;
using TravelApp.Domain.Media;
using TravelApp.Domain.MetaAccounts;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Tours;
using TravelApp.Domain.Users;
using TravelApp.Infrastructure.Identity;

namespace TravelApp.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IApplicationDbContext
{
    public DbSet<Agency> Agencies => Set<Agency>();
    public DbSet<BrandKit> BrandKits => Set<BrandKit>();
    public DbSet<User> AgencyUsers => Set<User>();
    public DbSet<MetaAccount> MetaAccounts => Set<MetaAccount>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Publication> Publications => Set<Publication>();
    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<MusicTrack> MusicTracks => Set<MusicTrack>();
    public DbSet<TravelApp.Domain.Folders.Folder> Folders => Set<TravelApp.Domain.Folders.Folder>();
    public DbSet<TravelApp.Domain.Samples.SamplePost> SamplePosts => Set<TravelApp.Domain.Samples.SamplePost>();
    public DbSet<Tour> Tours => Set<Tour>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<MetaConnectSession> MetaConnectSessions => Set<MetaConnectSession>();
    public DbSet<PaidAd> PaidAds => Set<PaidAd>();
    public DbSet<AdChange> AdChanges => Set<AdChange>();
    public DbSet<InsightSnapshot> InsightSnapshots => Set<InsightSnapshot>();
    public DbSet<InsightsSyncState> InsightsSyncStates => Set<InsightsSyncState>();
    public DbSet<AiVideoUsage> AiVideoUsages => Set<AiVideoUsage>();
    public DbSet<AgencyAiSettings> AgencyAiSettings => Set<AgencyAiSettings>();
    public DbSet<AgencyWhatsAppSettings> AgencyWhatsAppSettings => Set<AgencyWhatsAppSettings>();
    public DbSet<TravelApp.Domain.AccessKeys.AccessKey> AccessKeys => Set<TravelApp.Domain.AccessKeys.AccessKey>();
    public DbSet<TravelApp.Domain.AccessKeys.AccessKeyActivity> AccessKeyActivities => Set<TravelApp.Domain.AccessKeys.AccessKeyActivity>();
    public DbSet<TravelApp.Domain.WhatsApp.WhatsAppAccount> WhatsAppAccounts => Set<TravelApp.Domain.WhatsApp.WhatsAppAccount>();
    public DbSet<TravelApp.Domain.WhatsApp.WhatsAppConversation> WhatsAppConversations => Set<TravelApp.Domain.WhatsApp.WhatsAppConversation>();
    public DbSet<TravelApp.Domain.WhatsApp.WhatsAppMessage> WhatsAppMessages => Set<TravelApp.Domain.WhatsApp.WhatsAppMessage>();
    public DbSet<TravelApp.Domain.WhatsApp.WhatsAppTemplate> WhatsAppTemplates => Set<TravelApp.Domain.WhatsApp.WhatsAppTemplate>();

    public void DiscardChanges() => ChangeTracker.Clear();

    // ON CONFLICT DO NOTHING keeps concurrent first inserts (webhook vs. sync, two generations at the
    // start of a month) from failing on the unique index.

    public async Task<bool> InsertPaidAdIfMissingAsync(PaidAd ad, CancellationToken cancellationToken) =>
        await Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PaidAds" ("Id", "AgencyId", "PublicationId", "PostId", "MetaAccountId", "MetaAdId", "Status", "DailyBudget", "CreatedAt")
            VALUES ({ad.Id}, {ad.AgencyId}, {ad.PublicationId}, {ad.PostId}, {ad.MetaAccountId}, {ad.MetaAdId}, {ad.Status}, {ad.DailyBudget}, {ad.CreatedAt})
            ON CONFLICT ("MetaAdId") DO NOTHING
            """, cancellationToken) > 0;

    public Task EnsureAiVideoUsageAsync(AiVideoUsage blank, CancellationToken cancellationToken) =>
        Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AiVideoUsages" ("Id", "AgencyId", "Month", "ClipsUsed", "ClipsGenerated", "SecondsGenerated", "UpdatedAt")
            VALUES ({blank.Id}, {blank.AgencyId}, {blank.Month}, 0, 0, 0, {blank.UpdatedAt})
            ON CONFLICT ("AgencyId", "Month") DO NOTHING
            """, cancellationToken);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
