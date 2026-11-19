using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.WhatsApp;
using TravelApp.Application.Features.WhatsApp;
using TravelApp.Infrastructure.Meta;
using TravelApp.Infrastructure.Security;

namespace TravelApp.Application.Tests;

public sealed class WhatsAppWebhookTests
{
    private static IReadOnlyList<WhatsAppEvent> Parse(string json) => WhatsAppWebhookParser.Parse(JsonDocument.Parse(json).RootElement);

    private static string Envelope(string field, string value) => $$"""
        { "object": "whatsapp_business_account",
          "entry": [ { "id": "WABA1", "changes": [ { "field": "{{field}}",
            "value": { "messaging_product": "whatsapp", "metadata": { "display_phone_number": "15550000000", "phone_number_id": "PN1" }, {{value}} } } ] } ] }
        """;

    [Fact]
    public void Text_message_with_contact_is_read()
    {
        var events = Parse(Envelope("messages", """
            "contacts": [ { "profile": { "name": "Ayesha" }, "wa_id": "923001110001", "user_id": "PK.123" } ],
            "messages": [ { "from": "923001110001", "from_user_id": "PK.123", "id": "wamid.A", "timestamp": "1763330000", "type": "text", "text": { "body": "Hi (ref T1F150)" } } ]
            """));

        var m = Assert.IsType<InboundMessageEvent>(Assert.Single(events));
        Assert.Equal("PN1", m.PhoneNumberId);
        Assert.Equal("PK.123", m.UserId);
        Assert.Equal("923001110001", m.Phone);
        Assert.Equal("Ayesha", m.ProfileName);
        Assert.Equal("Hi (ref T1F150)", m.Text);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1763330000), m.SentAt);
    }

    [Fact]
    public void Customers_without_a_shared_phone_are_keyed_by_user_id()
    {
        var events = Parse(Envelope("messages", """
            "contacts": [ { "profile": { "name": "Bilal" }, "user_id": "PK.999" } ],
            "messages": [ { "from_user_id": "PK.999", "id": "wamid.B", "timestamp": "1763330000", "type": "text", "text": { "body": "Hello" } } ]
            """));
        var m = Assert.IsType<InboundMessageEvent>(Assert.Single(events));
        Assert.Equal("PK.999", m.UserId);
        Assert.Null(m.Phone);
    }

    [Fact]
    public void Older_payloads_fall_back_to_the_phone_number_as_id()
    {
        var events = Parse(Envelope("messages", """
            "contacts": [ { "profile": { "name": "Sara" }, "wa_id": "923009990000" } ],
            "messages": [ { "from": "923009990000", "id": "wamid.C", "timestamp": "1763330000", "type": "text", "text": { "body": "Hi" } } ]
            """));
        var m = Assert.IsType<InboundMessageEvent>(Assert.Single(events));
        Assert.Equal("923009990000", m.UserId);
        Assert.Equal("Sara", m.ProfileName);
    }

    [Fact]
    public void Ad_referral_is_kept()
    {
        var events = Parse(Envelope("messages", """
            "contacts": [ { "user_id": "PK.1" } ],
            "messages": [ { "from_user_id": "PK.1", "id": "wamid.D", "timestamp": "1763330000", "type": "text", "text": { "body": "Available?" },
              "referral": { "source_url": "https://fb.me/x", "source_id": "120001", "source_type": "ad", "headline": "Hunza", "ctwa_clid": "CLID1" } } ]
            """));
        var m = Assert.IsType<InboundMessageEvent>(Assert.Single(events));
        Assert.Equal("120001", m.ReferralSourceId);
        Assert.Equal("ad", m.ReferralSourceType);
        Assert.Equal("CLID1", m.CtwaClid);
        Assert.Contains("\"headline\"", m.ReferralJson);
    }

    [Fact]
    public void Voice_notes_carry_their_media_id()
    {
        var events = Parse(Envelope("messages", """
            "contacts": [ { "user_id": "PK.1" } ],
            "messages": [ { "from_user_id": "PK.1", "id": "wamid.E", "timestamp": "1763330000", "type": "audio", "audio": { "id": "MEDIA1", "mime_type": "audio/ogg; codecs=opus", "voice": true } } ]
            """));
        var m = Assert.IsType<InboundMessageEvent>(Assert.Single(events));
        Assert.Equal("audio", m.Type);
        Assert.Equal("MEDIA1", m.MediaId);
        Assert.Null(m.Text);
    }

    [Fact]
    public void Reactions_are_skipped_and_statuses_are_read()
    {
        var events = Parse(Envelope("messages", """
            "contacts": [ { "user_id": "PK.1" } ],
            "messages": [ { "from_user_id": "PK.1", "id": "wamid.F", "timestamp": "1763330000", "type": "reaction", "reaction": { "emoji": "👍" } } ],
            "statuses": [ { "id": "wamid.OUT", "status": "failed", "timestamp": "1763330001", "recipient_user_id": "PK.1",
              "pricing": { "billable": true, "category": "marketing", "pricing_model": "PMP" }, "errors": [ { "code": 131047, "title": "Re-engagement message" } ] } ]
            """));
        var s = Assert.IsType<StatusEvent>(Assert.Single(events));
        Assert.Equal("wamid.OUT", s.Wamid);
        Assert.Equal("failed", s.Status);
        Assert.True(s.Billable);
        Assert.Equal("marketing", s.Category);
        Assert.Equal("Re-engagement message", s.Error);
    }

    [Fact]
    public void Phone_app_echoes_and_id_changes_are_read()
    {
        var echo = Parse(Envelope("smb_message_echoes", """
            "message_echoes": [ { "from": "15550000000", "to": "923001110001", "to_user_id": "PK.123", "id": "wamid.G", "timestamp": "1763330000", "type": "text", "text": { "body": "From the phone" } } ]
            """));
        var e = Assert.IsType<EchoEvent>(Assert.Single(echo));
        Assert.Equal("PK.123", e.UserId);
        Assert.Equal("From the phone", e.Text);

        var change = Parse(Envelope("messages", """
            "messages": [ { "from_user_id": "PK.OLD", "id": "wamid.H", "timestamp": "1763330000", "type": "system", "system": { "type": "user_changed_user_id", "previous_user_id": "PK.OLD", "user_id": "PK.NEW" } } ]
            """));
        var c = Assert.IsType<UserIdChangedEvent>(Assert.Single(change));
        Assert.Equal(("PK.OLD", "PK.NEW"), (c.PreviousUserId, c.NewUserId));
    }

    [Fact]
    public void Template_updates_and_other_objects()
    {
        var template = Parse("""
            { "object": "whatsapp_business_account", "entry": [ { "id": "WABA1", "changes": [ { "field": "message_template_status_update",
              "value": { "event": "APPROVED", "message_template_id": 77, "message_template_name": "tour_followup", "message_template_language": "en" } } ] } ] }
            """);
        var t = Assert.IsType<TemplateStatusEvent>(Assert.Single(template));
        Assert.Equal(("WABA1", "77", "APPROVED"), (t.WabaId, t.TemplateId, t.Status));

        Assert.Empty(Parse("""{ "object": "page", "entry": [] }"""));
        Assert.Empty(Parse("[]"));
    }

    [Theory]
    [InlineData("STOP", WhatsAppKeyword.OptOut)]
    [InlineData("stop.", WhatsAppKeyword.OptOut)]
    [InlineData("band karo", WhatsAppKeyword.OptOut)]
    [InlineData("بند کریں", WhatsAppKeyword.OptOut)]
    [InlineData("START", WhatsAppKeyword.OptIn)]
    [InlineData("please don't stop sending offers", WhatsAppKeyword.None)]
    [InlineData(null, WhatsAppKeyword.None)]
    public void Opt_out_words(string? text, WhatsAppKeyword expected) => Assert.Equal(expected, WhatsAppKeywords.Classify(text));

    [Fact]
    public void Meta_signature_is_checked_against_the_raw_body()
    {
        var signature = new MetaWebhookSignature(
            Options.Create(new MetaOptions { AppSecret = "app-secret-for-tests" }),
            Options.Create(new WhatsAppOptions { WebhookVerifyToken = "verify-word" }));
        var body = Encoding.UTF8.GetBytes("""{"object":"whatsapp_business_account"}""");
        var header = signature.Sign(body);

        Assert.True(signature.Verify(header, body));
        Assert.True(signature.Verify(header.ToUpperInvariant().Replace("SHA256=", "sha256="), body));
        Assert.False(signature.Verify(header, Encoding.UTF8.GetBytes("""{"object":"whatsapp_business_account" }""")));
        Assert.False(signature.Verify(null, body));
        Assert.False(signature.Verify("sha256=nothex", body));
        Assert.True(signature.VerifyToken("verify-word"));
        Assert.False(signature.VerifyToken("other"));
        Assert.False(signature.VerifyToken(null));
    }
}
