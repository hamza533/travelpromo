using System.Text.RegularExpressions;
using TravelApp.Domain.Common;

namespace TravelApp.Domain.Agencies;

/// <summary>The AI companies an agency can bring its own account (API key) for.</summary>
public enum AiProvider
{
    OpenAI,
    Anthropic,
    Gemini,
    Mistral,
    DeepSeek,
    XAi,
    OpenRouter,
    Groq,
    /// <summary>Any OpenAI-compatible service at the agency's own address (self-hosted, Azure, …).</summary>
    Custom,
}

/// <summary>The AI jobs an agency's own model can take over from the built-in one.</summary>
public enum AiTask
{
    /// <summary>Hooks, captions, hashtags and on-screen text for every format.</summary>
    Copy,
    /// <summary>Turning free-text notes into a tour.</summary>
    Draft,
    /// <summary>Describing and tagging uploaded photos and videos (needs a model that can see images).</summary>
    Tagging,
    /// <summary>Answering customers on WhatsApp (the assistant).</summary>
    Chat,
}

/// <summary>
/// An agency's own AI model ("bring your own key"). When present and enabled for a job, that job
/// runs on the agency's provider and account instead of the built-in model. The key is stored
/// encrypted, is write-only (never read back) and only a short hint of it is kept for display.
/// </summary>
public sealed partial class AgencyAiSettings : Entity
{
    public const int MaxModelLength = 120;

    private AgencyAiSettings() { }

    public Guid AgencyId { get; private set; }
    public AiProvider Provider { get; private set; }
    public string Model { get; private set; } = null!;
    /// <summary>Only for <see cref="AiProvider.Custom"/>: the service's base address.</summary>
    public string? BaseUrl { get; private set; }
    public string ProtectedApiKey { get; private set; } = null!;
    /// <summary>Last 4 characters of the key, to tell keys apart in the UI.</summary>
    public string KeyHint { get; private set; } = null!;
    public bool UseForCopy { get; private set; }
    public bool UseForDrafts { get; private set; }
    public bool UseForTagging { get; private set; }
    public bool UseForChat { get; private set; }
    public DateTimeOffset? LastTestedAt { get; private set; }
    public bool? LastTestOk { get; private set; }
    public string? LastTestMessage { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid UpdatedByUserId { get; private set; }
    public uint Version { get; private set; }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._:/@+\-]*$")]
    private static partial Regex ModelPattern();

    public static AgencyAiSettings Create(Guid agencyId, AiProvider provider, string model, string? baseUrl, string protectedApiKey, string keyHint,
        bool useForCopy, bool useForDrafts, bool useForTagging, Guid userId, DateTimeOffset now, bool useForChat = false)
    {
        var settings = new AgencyAiSettings { AgencyId = agencyId };
        settings.Update(provider, model, baseUrl, protectedApiKey, keyHint, useForCopy, useForDrafts, useForTagging, userId, now, useForChat);
        return settings;
    }

    /// <summary>Changes the model; a null key keeps the current one (the UI never has it to send back).</summary>
    public void Update(AiProvider provider, string model, string? baseUrl, string? protectedApiKey, string? keyHint,
        bool useForCopy, bool useForDrafts, bool useForTagging, Guid userId, DateTimeOffset now, bool useForChat = false)
    {
        if (!Enum.IsDefined(provider)) throw new DomainException("Choose an AI provider.");
        var cleanModel = (model ?? string.Empty).Trim();
        if (cleanModel.Length == 0) throw new DomainException("Choose a model.");
        if (cleanModel.Length > MaxModelLength || !ModelPattern().IsMatch(cleanModel)) throw new DomainException("That model name doesn't look right. Copy it exactly as your provider lists it.");
        if (provider == AiProvider.Custom && string.IsNullOrWhiteSpace(baseUrl)) throw new DomainException("Enter the web address of your AI service.");
        if (protectedApiKey is null && ProtectedApiKey is null) throw new DomainException("Enter your API key.");
        if (!useForCopy && !useForDrafts && !useForTagging && !useForChat) throw new DomainException("Pick at least one job for your own model, or switch back to the built-in AI.");

        var cleanBaseUrl = provider == AiProvider.Custom ? NormalizeBaseUrl(baseUrl) : null;
        var changedTarget = Provider != provider || !string.Equals(BaseUrl, cleanBaseUrl, StringComparison.Ordinal) || protectedApiKey is not null;
        // A key belongs to one service: a new provider or a new custom address needs it pasted again.
        if (protectedApiKey is null && ProtectedApiKey is not null && (Provider != provider || !string.Equals(BaseUrl, cleanBaseUrl, StringComparison.Ordinal)))
            throw new DomainException(Provider != provider ? "Paste your API key for the new provider." : "Paste your API key again for the new address.");
        Provider = provider;
        Model = cleanModel;
        BaseUrl = cleanBaseUrl;
        if (protectedApiKey is not null)
        {
            ProtectedApiKey = protectedApiKey;
            KeyHint = keyHint ?? string.Empty;
        }
        UseForCopy = useForCopy;
        UseForDrafts = useForDrafts;
        UseForTagging = useForTagging;
        UseForChat = useForChat;
        UpdatedByUserId = userId;
        UpdatedAt = now;
        if (changedTarget) { LastTestedAt = null; LastTestOk = null; LastTestMessage = null; }
    }

    public bool UsesOwnModelFor(AiTask task) => task switch
    {
        AiTask.Copy => UseForCopy,
        AiTask.Draft => UseForDrafts,
        AiTask.Tagging => UseForTagging,
        AiTask.Chat => UseForChat,
        _ => false,
    };

    public void RecordTest(bool ok, string message, DateTimeOffset now)
    {
        LastTestedAt = now;
        LastTestOk = ok;
        LastTestMessage = message.Length > 300 ? message[..300] : message;
    }

    /// <summary>The comparable form of a custom address: trimmed, no trailing slash.</summary>
    public static string? NormalizeBaseUrl(string? baseUrl) =>
        string.IsNullOrWhiteSpace(baseUrl) ? null : baseUrl.Trim().TrimEnd('/');

    /// <summary>True when a saved key may be used for this provider and address (the same service it was issued for).</summary>
    public bool KeyFits(AiProvider provider, string? baseUrl) =>
        Provider == provider && (provider != AiProvider.Custom || string.Equals(BaseUrl, NormalizeBaseUrl(baseUrl), StringComparison.Ordinal));

    /// <summary>"…abcd": enough to tell two keys apart, never enough to use one.</summary>
    public static string HintOf(string apiKey)
    {
        var key = apiKey.Trim();
        return key.Length <= 8 ? "…" : $"…{key[^4..]}";
    }
}
