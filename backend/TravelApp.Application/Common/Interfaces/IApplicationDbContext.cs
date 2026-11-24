using Microsoft.EntityFrameworkCore;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Insights;
using TravelApp.Domain.Media;
using TravelApp.Domain.MetaAccounts;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Tours;
using TravelApp.Domain.Users;

namespace TravelApp.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<Agency> Agencies { get; }
    DbSet<BrandKit> BrandKits { get; }
    /// <summary>Domain users (the Identity store's <c>Users</c> set holds credentials).</summary>
    DbSet<User> AgencyUsers { get; }
    DbSet<MetaAccount> MetaAccounts { get; }
    DbSet<Campaign> Campaigns { get; }
    DbSet<Post> Posts { get; }
    DbSet<Publication> Publications { get; }
    DbSet<MediaFile> MediaFiles { get; }
    DbSet<MediaAsset> MediaAssets { get; }
    DbSet<MusicTrack> MusicTracks { get; }
    DbSet<TravelApp.Domain.Folders.Folder> Folders { get; }
    DbSet<TravelApp.Domain.Samples.SamplePost> SamplePosts { get; }
    DbSet<Tour> Tours { get; }
    DbSet<Invitation> Invitations { get; }
    DbSet<MetaConnectSession> MetaConnectSessions { get; }
    DbSet<PaidAd> PaidAds { get; }
    DbSet<AdChange> AdChanges { get; }
    DbSet<InsightSnapshot> InsightSnapshots { get; }
    DbSet<InsightsSyncState> InsightsSyncStates { get; }
    DbSet<AiVideoUsage> AiVideoUsages { get; }
    DbSet<AgencyAiSettings> AgencyAiSettings { get; }
    DbSet<AgencyWhatsAppSettings> AgencyWhatsAppSettings { get; }
    DbSet<TravelApp.Domain.AccessKeys.AccessKey> AccessKeys { get; }
    DbSet<TravelApp.Domain.AccessKeys.AccessKeyActivity> AccessKeyActivities { get; }
    DbSet<TravelApp.Domain.WhatsApp.WhatsAppAccount> WhatsAppAccounts { get; }
    DbSet<TravelApp.Domain.WhatsApp.WhatsAppConversation> WhatsAppConversations { get; }
    DbSet<TravelApp.Domain.WhatsApp.WhatsAppMessage> WhatsAppMessages { get; }
    DbSet<TravelApp.Domain.WhatsApp.WhatsAppTemplate> WhatsAppTemplates { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Forgets every tracked change (after a failed unit of work, before recording the failure).</summary>
    void DiscardChanges();

    // Inserts that can race with another request; an existing row (same unique key) is kept as is.

    /// <summary>Adds the ad unless one with the same Meta ad id exists. Returns whether it was added.</summary>
    Task<bool> InsertPaidAdIfMissingAsync(PaidAd ad, CancellationToken cancellationToken);

    /// <summary>Makes sure the agency's usage row for the month exists (then load it to change it).</summary>
    Task EnsureAiVideoUsageAsync(AiVideoUsage blank, CancellationToken cancellationToken);
}
