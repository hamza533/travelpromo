using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Application.Features.WhatsApp;

/// <summary>A ready tap-to-chat link: the wa.me address, the message it opens with and the number.</summary>
public sealed record WhatsAppChatLink(string Url, string Message, string InternationalNumber)
{
    public string DisplayNumber => WhatsAppLink.Display(InternationalNumber);
    /// <summary>Facebook: links are clickable.</summary>
    public string FacebookLine => $"Chat with us on WhatsApp: {Url}";
    /// <summary>Instagram: captions don't make links clickable, so the number goes in as text.</summary>
    public string InstagramLine => $"WhatsApp us: {DisplayNumber}";
}

/// <summary>Why a link can't be made, in plain words for the UI (null when it can).</summary>
public sealed record WhatsAppLinkDto(bool Available, string? Url, string? Message, string? Reason)
{
    public static WhatsAppLinkDto From(WhatsAppChatLink link) => new(true, link.Url, link.Message, null);
    public static WhatsAppLinkDto Unavailable(string reason) => new(false, null, null, reason);
}

/// <summary>Builds WhatsApp chat links from the agency's number, its message template and the tour.</summary>
public sealed class WhatsAppLinks(IApplicationDbContext db)
{
    public const string SwitchedOff = "Chat links are switched off. Turn them on in Settings → WhatsApp.";
    public const string NoNumber = "Add your WhatsApp number and country in Settings → Agency profile.";

    internal sealed record AgencyContext(string AgencyName, string? InternationalNumber, AgencyWhatsAppSettings Settings);

    internal async Task<AgencyContext> LoadAsync(Guid agencyId, CancellationToken ct)
    {
        var agency = await db.Agencies.AsNoTracking()
            .Where(a => a.Id == agencyId)
            .Select(a => new { a.Name, a.WhatsAppNumber, a.CountryCode })
            .SingleAsync(ct);
        var settings = await db.AgencyWhatsAppSettings.AsNoTracking().SingleOrDefaultAsync(s => s.AgencyId == agencyId, ct)
            ?? AgencyWhatsAppSettings.CreateDefault(agencyId, DateTimeOffset.UnixEpoch);
        return new AgencyContext(agency.Name, WhatsAppLink.Normalize(agency.WhatsAppNumber, agency.CountryCode), settings);
    }

    internal static WhatsAppChatLink? Build(AgencyContext context, string? tourTitle, string? refCode)
    {
        if (context.InternationalNumber is null) return null;
        var message = WhatsAppLink.RenderMessage(context.Settings.LinkMessageTemplate, context.AgencyName, tourTitle, refCode);
        return new WhatsAppChatLink(WhatsAppLink.Url(context.InternationalNumber, message), message, context.InternationalNumber);
    }

    /// <summary>The link for a post (its campaign's tour), or why there is none. <paramref name="requireLinksOn"/>: respect the chat-links switch (chat ads don't).</summary>
    public async Task<(WhatsAppChatLink? Link, string? Reason)> ForPostAsync(Guid agencyId, Guid postId, CancellationToken ct, bool requireLinksOn = true)
    {
        var context = await LoadAsync(agencyId, ct);
        if (requireLinksOn && !context.Settings.LinksEnabled) return (null, SwitchedOff);
        if (context.InternationalNumber is null) return (null, NoNumber);

        var source = await (
                from p in db.Posts.AsNoTracking()
                join c in db.Campaigns.AsNoTracking() on p.CampaignId equals c.Id
                where p.Id == postId && p.AgencyId == agencyId
                select new { CampaignTitle = c.Title, c.TourId })
            .SingleOrDefaultAsync(ct);
        if (source is null) return (null, "That post no longer exists.");

        var tour = source.TourId is { } tourId
            ? await db.Tours.AsNoTracking().Where(t => t.Id == tourId && t.AgencyId == agencyId)
                .Select(t => new { t.Title, t.RefCode }).SingleOrDefaultAsync(ct)
            : null;
        return (Build(context, tour?.Title ?? source.CampaignTitle, tour?.RefCode), null);
    }

    /// <summary>The link for a tour, or why there is none. Respects the on/off switch.</summary>
    public async Task<(WhatsAppChatLink? Link, string? Reason)> ForTourAsync(Guid agencyId, Guid tourId, CancellationToken ct)
    {
        var context = await LoadAsync(agencyId, ct);
        if (!context.Settings.LinksEnabled) return (null, SwitchedOff);
        if (context.InternationalNumber is null) return (null, NoNumber);

        var tour = await db.Tours.AsNoTracking().Where(t => t.Id == tourId && t.AgencyId == agencyId)
            .Select(t => new { t.Title, t.RefCode }).SingleOrDefaultAsync(ct);
        return tour is null ? (null, "That tour no longer exists.") : (Build(context, tour.Title, tour.RefCode), null);
    }
}
