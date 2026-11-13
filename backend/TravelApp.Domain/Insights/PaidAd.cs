using TravelApp.Domain.Common;

namespace TravelApp.Domain.Insights;

/// <summary>
/// A Marketing API ad this platform created from a publication. Meta is the source of truth;
/// this is a synced copy (status, budget, end date) plus our own audit trail of changes.
/// Every ad starts PAUSED: nothing is spent until someone activates it explicitly.
/// </summary>
public sealed class PaidAd : Entity
{
    public const string Active = "ACTIVE";
    public const string Paused = "PAUSED";

    private PaidAd() { }

    public Guid AgencyId { get; private set; }
    public Guid PublicationId { get; private set; }
    public Guid PostId { get; private set; }
    public Guid MetaAccountId { get; private set; }
    public string MetaAdId { get; private set; } = null!;
    public string? MetaAdSetId { get; private set; }
    public string? MetaCampaignId { get; private set; }
    /// <summary>Meta's effective status: ACTIVE, PAUSED, CAMPAIGN_PAUSED, PENDING_REVIEW, DISAPPROVED…</summary>
    public string Status { get; private set; } = null!;
    /// <summary>In the ad account's currency (major units).</summary>
    public decimal DailyBudget { get; private set; }
    public string? Currency { get; private set; }
    public DateTimeOffset? EndTime { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastSyncedAt { get; private set; }
    public string? LastError { get; private set; }
    public uint Version { get; private set; }

    public bool IsActive => Status == Active;

    /// <summary>
    /// Ad, ad set and campaign ids and the account currency are all known, so status and budget can
    /// be changed. Without the currency a budget can't be converted to Meta's minor units (yen has
    /// none, dollars have cents), and guessing wrong would set a 100× budget.
    /// </summary>
    public bool IsManageable => MetaAdSetId is not null && MetaCampaignId is not null && Currency is not null && Status is not ("DELETED" or "ARCHIVED");

    public static PaidAd FromPublication(Guid agencyId, Guid publicationId, Guid postId, Guid metaAccountId, string metaAdId, decimal dailyBudget, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(metaAdId)) throw new DomainException("This ad is missing its Facebook reference.");
        return new PaidAd
        {
            AgencyId = agencyId,
            PublicationId = publicationId,
            PostId = postId,
            MetaAccountId = metaAccountId,
            MetaAdId = metaAdId,
            Status = Paused,
            DailyBudget = dailyBudget,
            CreatedAt = now,
        };
    }

    public void ApplySync(string? adSetId, string? campaignId, string status, decimal? dailyBudget, string? currency, DateTimeOffset? endTime, DateTimeOffset now)
    {
        MetaAdSetId = adSetId ?? MetaAdSetId;
        MetaCampaignId = campaignId ?? MetaCampaignId;
        Status = string.IsNullOrWhiteSpace(status) ? Status : status.Trim().ToUpperInvariant();
        DailyBudget = dailyBudget ?? DailyBudget;
        Currency = currency ?? Currency;
        EndTime = endTime;
        LastSyncedAt = now;
        LastError = null;
    }

    public void SyncFailed(string error, DateTimeOffset now)
    {
        LastError = error.Length > 500 ? error[..500] : error;
        LastSyncedAt = now;
    }

    /// <summary>Records a status change Meta accepted.</summary>
    public AdChange ChangeStatus(bool activate, Guid userId, DateTimeOffset now)
    {
        EnsureManageable();
        var before = Status;
        Status = activate ? Active : Paused;
        return AdChange.Record(Id, userId, activate ? AdChangeAction.Activated : AdChangeAction.Paused, $"{before} → {Status}", now);
    }

    public AdChange ChangeBudget(decimal dailyBudget, Guid userId, DateTimeOffset now)
    {
        EnsureManageable();
        if (dailyBudget <= 0) throw new DomainException("The daily budget must be above 0.");
        var before = DailyBudget;
        DailyBudget = dailyBudget;
        return AdChange.Record(Id, userId, AdChangeAction.BudgetChanged, $"{before:0.##} → {dailyBudget:0.##} {Currency}".Trim(), now);
    }

    public AdChange ChangeEndTime(DateTimeOffset? endTime, Guid userId, DateTimeOffset now)
    {
        EnsureManageable();
        if (endTime is { } end && end <= now) throw new DomainException("The end date must be in the future.");
        var before = EndTime;
        EndTime = endTime;
        return AdChange.Record(Id, userId, AdChangeAction.EndDateChanged, $"{Format(before)} → {Format(endTime)}", now);
    }

    private static string Format(DateTimeOffset? t) => t?.ToString("yyyy-MM-dd") ?? "no end date";

    private void EnsureManageable()
    {
        if (!IsManageable) throw new DomainException("This ad can't be changed yet. Refresh it from Meta first.");
    }
}

public enum AdChangeAction
{
    Activated,
    Paused,
    BudgetChanged,
    EndDateChanged,
}

/// <summary>Audit trail: who changed what on an ad, when.</summary>
public sealed class AdChange : Entity
{
    private AdChange() { }

    public Guid PaidAdId { get; private set; }
    public Guid UserId { get; private set; }
    public AdChangeAction Action { get; private set; }
    public string Detail { get; private set; } = null!;
    public DateTimeOffset At { get; private set; }

    internal static AdChange Record(Guid adId, Guid userId, AdChangeAction action, string detail, DateTimeOffset now) => new()
    {
        PaidAdId = adId,
        UserId = userId,
        Action = action,
        Detail = detail,
        At = now,
    };
}
