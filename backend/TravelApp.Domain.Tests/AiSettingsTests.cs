using TravelApp.Domain.Agencies;
using TravelApp.Domain.Common;
using Xunit;

namespace TravelApp.Domain.Tests;

public sealed class AiSettingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 7, 9, 0, 0, TimeSpan.Zero);

    private static AgencyAiSettings Settings() =>
        AgencyAiSettings.Create(Guid.NewGuid(), AiProvider.OpenAI, "gpt-5.4-mini", null, "protected", "…wxyz", true, true, false, Guid.NewGuid(), Now);

    [Fact]
    public void Own_model_applies_only_to_the_chosen_jobs()
    {
        var s = Settings();
        Assert.True(s.UsesOwnModelFor(AiTask.Copy));
        Assert.True(s.UsesOwnModelFor(AiTask.Draft));
        Assert.False(s.UsesOwnModelFor(AiTask.Tagging));
    }

    [Fact]
    public void Updating_without_a_key_keeps_it_and_a_new_target_clears_the_test()
    {
        var s = Settings();
        s.RecordTest(true, "Connected.", Now);
        s.Update(AiProvider.OpenAI, "gpt-5.4", null, null, null, true, false, false, Guid.NewGuid(), Now);
        Assert.Equal("protected", s.ProtectedApiKey);
        Assert.True(s.LastTestOk); // same provider and key: the test still holds

        s.Update(AiProvider.Anthropic, "claude-sonnet-5-5", null, "protected-2", "…9999", true, false, false, Guid.NewGuid(), Now);
        Assert.Null(s.LastTestOk);
        Assert.Equal("protected-2", s.ProtectedApiKey);
    }

    [Fact]
    public void A_saved_key_never_moves_to_another_provider_or_address()
    {
        var s = Settings();
        Assert.Throws<DomainException>(() => s.Update(AiProvider.Anthropic, "claude-sonnet-5-5", null, null, null, true, false, false, Guid.NewGuid(), Now));

        s.Update(AiProvider.Custom, "llama3.3:70b", "https://a.example.com/v1", "protected-a", "…aaaa", true, false, false, Guid.NewGuid(), Now);
        Assert.True(s.KeyFits(AiProvider.Custom, "https://a.example.com/v1/ "));
        Assert.False(s.KeyFits(AiProvider.Custom, "https://b.example.com/v1"));
        Assert.Throws<DomainException>(() => s.Update(AiProvider.Custom, "llama3.3:70b", "https://b.example.com/v1", null, null, true, false, false, Guid.NewGuid(), Now));

        // Same address written differently is the same service: the key and the last test stay.
        s.RecordTest(true, "Connected.", Now);
        s.Update(AiProvider.Custom, "llama3.3:70b", "https://a.example.com/v1/", null, null, true, false, false, Guid.NewGuid(), Now);
        Assert.True(s.LastTestOk);
    }

    [Fact]
    public void Validation_rejects_unusable_settings()
    {
        var s = Settings();
        Assert.Throws<DomainException>(() => s.Update(AiProvider.OpenAI, " ", null, null, null, true, false, false, Guid.NewGuid(), Now));
        Assert.Throws<DomainException>(() => s.Update(AiProvider.OpenAI, "gpt 5 please", null, null, null, true, false, false, Guid.NewGuid(), Now));
        Assert.Throws<DomainException>(() => s.Update(AiProvider.Custom, "llama3.3", null, "protected-x", "…xxxx", true, false, false, Guid.NewGuid(), Now));
        Assert.Throws<DomainException>(() => s.Update(AiProvider.OpenAI, "gpt-5.4", null, null, null, false, false, false, Guid.NewGuid(), Now));
        Assert.Throws<DomainException>(() => AgencyAiSettings.Create(Guid.NewGuid(), AiProvider.OpenAI, "gpt-5.4", null, null!, "", true, false, false, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Custom_endpoints_keep_their_address_and_presets_drop_it()
    {
        var s = Settings();
        s.Update(AiProvider.Custom, "llama3.3:70b", "https://ai.example.com/v1/", "protected-c", "…cccc", true, false, false, Guid.NewGuid(), Now);
        Assert.Equal("https://ai.example.com/v1", s.BaseUrl);
        s.Update(AiProvider.Mistral, "mistral-large-latest", "https://ignored.example.com", "protected-m", "…mmmm", true, false, false, Guid.NewGuid(), Now);
        Assert.Null(s.BaseUrl);
    }

    [Fact]
    public void Key_hint_never_reveals_short_keys()
    {
        Assert.Equal("…", AgencyAiSettings.HintOf("abc"));
        Assert.Equal("…7890", AgencyAiSettings.HintOf("sk-proj-1234567890"));
    }
}
