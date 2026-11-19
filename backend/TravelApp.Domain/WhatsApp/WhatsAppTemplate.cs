using System.Text.RegularExpressions;
using TravelApp.Domain.Common;

namespace TravelApp.Domain.WhatsApp;

/// <summary>Meta's message categories; they set the price of a follow-up.</summary>
public enum TemplateCategory
{
    /// <summary>Promotions and re-engagement ("Still interested in Hunza?").</summary>
    Marketing,
    /// <summary>An update about something the customer asked for.</summary>
    Utility,
}

public enum TemplateStatus
{
    /// <summary>Not sent to Meta yet (or sending failed).</summary>
    Draft,
    Pending,
    Approved,
    Rejected,
    Paused,
    Disabled,
}

/// <summary>What a follow-up is for (each agency has one template per purpose).</summary>
public enum TemplatePurpose
{
    /// <summary>"Hi {{1}}! Are you still interested in {{2}}?" — {{1}} name, {{2}} tour.</summary>
    StillInterested,
    /// <summary>"Hi {{1}}, an update on your enquiry about {{2}}: {{3}}" — {{3}} written by the team.</summary>
    EnquiryUpdate,
}

/// <summary>
/// A follow-up message pre-approved by Meta. Outside the 24-hour window WhatsApp only delivers
/// approved templates, and charges per message (billed to the agency's WhatsApp account).
/// </summary>
public sealed partial class WhatsAppTemplate : Entity
{
    public const int MaxBodyLength = 1024;

    private WhatsAppTemplate() { }

    public Guid AgencyId { get; private set; }
    public Guid WhatsAppAccountId { get; private set; }
    public TemplatePurpose Purpose { get; private set; }
    /// <summary>Meta's name for it: lowercase, digits and underscores, unique within the business account.</summary>
    public string Name { get; private set; } = null!;
    public TemplateCategory Category { get; private set; }
    /// <summary>Meta language code, e.g. "en".</summary>
    public string Language { get; private set; } = null!;
    /// <summary>Text with numbered placeholders {{1}}, {{2}}…</summary>
    public string Body { get; private set; } = null!;
    public TemplateStatus Status { get; private set; }
    public string? MetaTemplateId { get; private set; }
    public string? RejectionReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public uint Version { get; private set; }

    [GeneratedRegex(@"\{\{(\d+)\}\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^[a-z0-9_]{1,512}$")]
    private static partial Regex NamePattern();

    public static (string Body, TemplateCategory Category) DefaultFor(TemplatePurpose purpose) => purpose switch
    {
        TemplatePurpose.StillInterested => ("Hi {{1}}! Are you still interested in {{2}}? Reply here and we'll help you plan your trip.", TemplateCategory.Marketing),
        TemplatePurpose.EnquiryUpdate => ("Hi {{1}}, an update on your enquiry about {{2}}: {{3}}. Reply here if you have any questions.", TemplateCategory.Utility),
        _ => throw new DomainException("Unknown follow-up."),
    };

    /// <summary>How many values the body expects.</summary>
    public int ParameterCount => Placeholder().Matches(Body).Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max();

    public static WhatsAppTemplate Create(Guid agencyId, Guid accountId, TemplatePurpose purpose, string name, string language, string? body, DateTimeOffset now)
    {
        var (defaultBody, category) = DefaultFor(purpose);
        var template = new WhatsAppTemplate
        {
            AgencyId = agencyId,
            WhatsAppAccountId = accountId,
            Purpose = purpose,
            Category = category,
            Language = string.IsNullOrWhiteSpace(language) ? "en" : language.Trim(),
            Status = TemplateStatus.Draft,
            CreatedAt = now,
        };
        template.Rename(name);
        template.Edit(body ?? defaultBody, now);
        return template;
    }

    private void Rename(string name)
    {
        var clean = name.Trim().ToLowerInvariant();
        if (!NamePattern().IsMatch(clean)) throw new DomainException("Template names use lowercase letters, digits and underscores.");
        Name = clean;
    }

    /// <summary>New text: goes back to Meta for approval (a new name, since approved templates can't change their body freely).</summary>
    public void Edit(string body, DateTimeOffset now)
    {
        var clean = (body ?? string.Empty).Trim();
        if (clean.Length == 0) throw new DomainException("Write the follow-up text.");
        if (clean.Length > MaxBodyLength) throw new DomainException($"Keep the follow-up under {MaxBodyLength} characters.");
        var expected = Purpose == TemplatePurpose.EnquiryUpdate ? 3 : 2;
        var numbers = Placeholder().Matches(clean).Select(m => int.Parse(m.Groups[1].Value)).ToHashSet();
        if (!Enumerable.Range(1, expected).All(numbers.Contains) || numbers.Any(n => n > expected))
            throw new DomainException(expected == 3
                ? "Keep {{1}} (name), {{2}} (tour) and {{3}} (your update) in the text."
                : "Keep {{1}} (name) and {{2}} (tour) in the text.");
        if (clean.StartsWith("{{", StringComparison.Ordinal) || clean.TrimEnd('.', '!', '?').EndsWith("}}", StringComparison.Ordinal))
            throw new DomainException("Meta doesn't accept a follow-up that starts or ends with a placeholder.");
        if (Body is not null && Body != clean)
        {
            Status = TemplateStatus.Draft;
            MetaTemplateId = null;
            RejectionReason = null;
        }
        Body = clean;
        UpdatedAt = now;
    }

    /// <summary>A changed text goes to Meta as a new template (new name); this record follows it.</summary>
    public void Replace(string newName, string body, DateTimeOffset now)
    {
        var previousName = Name;
        Rename(newName);
        try
        {
            Edit(body, now);
        }
        catch
        {
            Name = previousName;
            throw;
        }
        Status = TemplateStatus.Draft;
        MetaTemplateId = null;
        RejectionReason = null;
    }

    public void Submitted(string metaTemplateId, DateTimeOffset now)
    {
        MetaTemplateId = metaTemplateId;
        Status = TemplateStatus.Pending;
        RejectionReason = null;
        UpdatedAt = now;
    }

    public void SubmitFailed(string reason, DateTimeOffset now)
    {
        Status = TemplateStatus.Draft;
        RejectionReason = reason.Length > 300 ? reason[..300] : reason;
        UpdatedAt = now;
    }

    /// <summary>Meta's verdict (APPROVED, REJECTED, PAUSED, DISABLED, PENDING…).</summary>
    public void ApplyMetaStatus(string status, string? reason, DateTimeOffset now)
    {
        Status = status.Trim().ToUpperInvariant() switch
        {
            "APPROVED" => TemplateStatus.Approved,
            "REJECTED" => TemplateStatus.Rejected,
            "PAUSED" => TemplateStatus.Paused,
            "DISABLED" or "DELETED" => TemplateStatus.Disabled,
            "PENDING" or "IN_APPEAL" => TemplateStatus.Pending,
            _ => Status,
        };
        RejectionReason = Status == TemplateStatus.Rejected && !string.IsNullOrWhiteSpace(reason) && reason != "NONE" ? reason : null;
        UpdatedAt = now;
    }

    /// <summary>The message as the customer sees it.</summary>
    public string Render(IReadOnlyList<string> values) =>
        Placeholder().Replace(Body, m => int.Parse(m.Groups[1].Value) is var i && i >= 1 && i <= values.Count ? values[i - 1] : m.Value);

    /// <summary>A name unique to this agency and version, e.g. "tp_still_interested_3f9a1c".</summary>
    public static string NameFor(TemplatePurpose purpose, Guid agencyId, DateTimeOffset now) =>
        $"tp_{(purpose == TemplatePurpose.StillInterested ? "still_interested" : "enquiry_update")}_{agencyId.ToString("N")[..6]}_{now.ToUnixTimeSeconds() % 1_000_000:D6}";
}
