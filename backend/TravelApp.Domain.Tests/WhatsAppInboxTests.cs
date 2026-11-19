using TravelApp.Domain.Common;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Domain.Tests;

public sealed class WhatsAppInboxTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

    private static WhatsAppConversation NewChat() => WhatsAppConversation.Start(Guid.NewGuid(), Guid.NewGuid(), "PK.1", "+92 300 1110001", "Ayesha", Now);

    [Fact]
    public void Reply_window_is_24_hours_from_the_last_customer_message()
    {
        var chat = NewChat();
        Assert.False(chat.IsWindowOpen(Now)); // no customer message yet
        chat.RecordInbound("Hi", Now, Now);
        Assert.True(chat.IsWindowOpen(Now.AddHours(23.9)));
        Assert.False(chat.IsWindowOpen(Now.AddHours(24)));
        // An older message arriving late doesn't move the window back.
        chat.RecordInbound("earlier", Now.AddHours(-5), Now);
        Assert.Equal(Now.AddHours(24), chat.WindowClosesAt);
        Assert.Equal("923001110001", chat.CustomerPhone);
    }

    [Fact]
    public void Customer_messages_mark_the_chat_as_waiting()
    {
        var chat = NewChat();
        chat.RecordInbound("Hi", Now, Now);
        chat.RecordInbound("Price?", Now.AddMinutes(1), Now);
        Assert.Equal(ConversationStatus.NeedsReply, chat.Status);
        Assert.Equal(2, chat.UnreadCount);
        Assert.Equal("Price?", chat.LastMessagePreview);
        chat.MarkRead();
        Assert.Equal(0, chat.UnreadCount);
    }

    [Fact]
    public void A_staff_reply_pauses_the_assistant_and_assistant_replies_are_counted()
    {
        var chat = NewChat();
        chat.RecordInbound("Hi", Now, Now);
        chat.RecordOutbound("Hello!", MessageAuthor.Assistant, Now);
        chat.RecordOutbound("More info", MessageAuthor.Assistant, Now);
        Assert.Equal(2, chat.AiRepliesSinceHuman);
        Assert.False(chat.AiPaused);
        Assert.Equal(ConversationStatus.Open, chat.Status);

        chat.RecordOutbound("I'll take it from here", MessageAuthor.Staff, Now);
        Assert.True(chat.AiPaused);
        Assert.Equal(0, chat.AiRepliesSinceHuman);

        chat.Resume();
        Assert.False(chat.AiPaused);
    }

    [Fact]
    public void Handover_waits_for_a_person_and_stops_the_assistant_queue()
    {
        var chat = NewChat();
        chat.RecordInbound("I want to book", Now, Now);
        chat.ScheduleAssistant(Now.AddSeconds(8));
        Assert.NotNull(chat.AssistantDueAt);
        chat.HandOver("Wants to book.", Now);
        Assert.True(chat.AiPaused);
        Assert.Null(chat.AssistantDueAt);
        Assert.Equal(ConversationStatus.NeedsReply, chat.Status);
        chat.ScheduleAssistant(Now.AddSeconds(8));
        Assert.Null(chat.AssistantDueAt); // paused chats aren't queued
    }

    [Fact]
    public void Opt_out_blocks_follow_ups_until_the_customer_opts_back_in()
    {
        var chat = NewChat();
        chat.SetFollowUpOptIn(true);
        chat.OptOut(Now);
        Assert.True(chat.IsOptedOut);
        Assert.False(chat.FollowUpOptIn);
        Assert.Throws<DomainException>(() => chat.SetFollowUpOptIn(true));
        chat.OptIn();
        Assert.False(chat.IsOptedOut);
    }

    [Fact]
    public void Source_is_set_once_and_customer_id_changes_are_remembered()
    {
        var chat = NewChat();
        var tour = Guid.NewGuid();
        chat.AttributeTo(ConversationSource.Link, tour, null, null, null);
        chat.AttributeTo(ConversationSource.Ad, Guid.NewGuid(), null, null, "CLID");
        Assert.Equal((ConversationSource.Link, tour), (chat.Source, chat.SourceTourId));

        chat.ChangeCustomerId("PK.2");
        Assert.Equal("PK.2", chat.CustomerUserId);
        Assert.Equal(["PK.1"], chat.PreviousCustomerUserIds);
    }

    [Fact]
    public void Assistant_lead_updates_fill_gaps_and_qualify_the_lead()
    {
        var chat = NewChat();
        chat.UpdateLead(new WhatsAppLead { Name = "Ayesha K.", Notes = "VIP" }, null);
        chat.MergeLead(new WhatsAppLead { Name = null, TravelDates = "Early June", GroupSize = 2, Notes = "  " });
        Assert.Equal("Ayesha K.", chat.Lead.Name);
        Assert.Equal("VIP", chat.Lead.Notes);
        Assert.Equal(2, chat.Lead.GroupSize);
        Assert.Equal(LeadStatus.Qualified, chat.LeadStatus);
    }

    [Fact]
    public void Delivery_updates_only_move_forward()
    {
        var message = WhatsAppMessage.Outgoing(Guid.NewGuid(), Guid.NewGuid(), MessageAuthor.Staff, Guid.NewGuid(), "Hello", Now);
        message.MarkSent("wamid.1", Now);
        message.ApplyDeliveryStatus("read", false, "service", null, Now);
        message.ApplyDeliveryStatus("delivered", null, null, null, Now);
        Assert.Equal(MessageStatus.Read, message.Status);
        Assert.Equal("service", message.PricingCategory);
        message.ApplyDeliveryStatus("failed", null, null, "Not delivered", Now);
        Assert.Equal(MessageStatus.Failed, message.Status);
    }

    [Fact]
    public void Edited_suggestions_are_sent_as_the_team_member()
    {
        var unchanged = WhatsAppMessage.Suggestion(Guid.NewGuid(), Guid.NewGuid(), "Hi!", null, Now);
        unchanged.ApproveSuggestion("Hi!", Guid.NewGuid(), Now);
        Assert.Equal((MessageAuthor.Assistant, MessageStatus.Pending), (unchanged.Author, unchanged.Status));

        var edited = WhatsAppMessage.Suggestion(Guid.NewGuid(), Guid.NewGuid(), "Hi!", null, Now);
        edited.ApproveSuggestion("Hi Ayesha!", Guid.NewGuid(), Now);
        Assert.Equal((MessageAuthor.Staff, "Hi Ayesha!"), (edited.Author, edited.Text));
        Assert.Throws<DomainException>(() => edited.Discard(Now));
    }

    [Fact]
    public void Empty_or_too_long_messages_are_refused()
    {
        Assert.Throws<DomainException>(() => WhatsAppMessage.Outgoing(Guid.NewGuid(), Guid.NewGuid(), MessageAuthor.Staff, null, "  ", Now));
        Assert.Throws<DomainException>(() => WhatsAppMessage.Outgoing(Guid.NewGuid(), Guid.NewGuid(), MessageAuthor.Staff, null, new string('x', 4097), Now));
    }
}

public sealed class WhatsAppAssistantSettingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

    private static TravelApp.Domain.Agencies.AgencyWhatsAppSettings Hours(int days, string? opens, string? closes)
    {
        var s = TravelApp.Domain.Agencies.AgencyWhatsAppSettings.CreateDefault(Guid.NewGuid(), Now);
        s.UpdateAssistant(TravelApp.Domain.Agencies.AssistantMode.Suggest, true, null, null, null, 8, true, days,
            opens is null ? null : TimeOnly.Parse(opens), closes is null ? null : TimeOnly.Parse(closes), Guid.NewGuid(), Now);
        return s;
    }

    [Fact]
    public void Day_hours_respect_the_days_and_times()
    {
        var weekdays = Hours(0b0111110, "09:00", "18:00"); // Mon–Fri
        Assert.True(weekdays.IsOpenAt(new DateTime(2026, 11, 17, 10, 0, 0)));   // Tuesday 10:00
        Assert.False(weekdays.IsOpenAt(new DateTime(2026, 11, 17, 18, 0, 0)));  // closing time
        Assert.False(weekdays.IsOpenAt(new DateTime(2026, 11, 22, 10, 0, 0)));  // Sunday
    }

    [Fact]
    public void Overnight_hours_belong_to_the_day_they_start()
    {
        var nights = Hours(0b0000001, "22:00", "06:00"); // Sunday night only
        Assert.True(nights.IsOpenAt(new DateTime(2026, 11, 22, 23, 0, 0)));  // Sunday 23:00
        Assert.True(nights.IsOpenAt(new DateTime(2026, 11, 23, 5, 0, 0)));   // Monday 05:00 (Sunday's shift)
        Assert.False(nights.IsOpenAt(new DateTime(2026, 11, 23, 23, 0, 0))); // Monday night
    }

    [Fact]
    public void Without_times_the_open_days_decide()
    {
        Assert.True(Hours(0b1111111, null, null).IsOpenAt(new DateTime(2026, 11, 17, 3, 0, 0)));
        Assert.False(Hours(0b1000000, null, null).IsOpenAt(new DateTime(2026, 11, 17, 3, 0, 0)));
        Assert.Throws<DomainException>(() => Hours(0b1111111, "09:00", null));
    }

    [Fact]
    public void Defaults_and_limits()
    {
        var s = TravelApp.Domain.Agencies.AgencyWhatsAppSettings.CreateDefault(Guid.NewGuid(), Now);
        Assert.Equal(TravelApp.Domain.Agencies.AssistantMode.Off, s.AssistantMode);
        Assert.True(s.VoiceNotesEnabled);
        Assert.Equal(TravelApp.Domain.Agencies.AgencyWhatsAppSettings.DefaultHandoverMessage, s.HandoverMessageOrDefault);
        Assert.Throws<DomainException>(() => s.UpdateAssistant(TravelApp.Domain.Agencies.AssistantMode.Auto, true, null, null, null, 0, true, 127, null, null, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Tour_assistant_details_are_cleaned()
    {
        var tour = TravelApp.Domain.Tours.Tour.Create(Guid.NewGuid(), "5 Days in Hunza", "Hunza", 5, 85000m, "PKR", "Day 1", [], null, Now);
        tour.UpdateAssistantDetails([" Hotels ", "", "Hotels", "Breakfast"], null, "  Every Friday ", " ", Now);
        Assert.Equal(["Hotels", "Breakfast"], tour.Inclusions);
        Assert.Empty(tour.Exclusions);
        Assert.Equal("Every Friday", tour.Departures);
        Assert.Null(tour.AssistantNotes);
    }
}

public sealed class WhatsAppTemplateTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

    private static WhatsAppTemplate Make(TemplatePurpose purpose, string? body = null) =>
        WhatsAppTemplate.Create(Guid.NewGuid(), Guid.NewGuid(), purpose, WhatsAppTemplate.NameFor(purpose, Guid.NewGuid(), Now), "en", body, Now);

    [Fact]
    public void Defaults_have_the_right_category_and_placeholders()
    {
        var still = Make(TemplatePurpose.StillInterested);
        var update = Make(TemplatePurpose.EnquiryUpdate);
        Assert.Equal((TemplateCategory.Marketing, 2), (still.Category, still.ParameterCount));
        Assert.Equal((TemplateCategory.Utility, 3), (update.Category, update.ParameterCount));
        Assert.Equal(TemplateStatus.Draft, still.Status);
        Assert.Matches("^tp_still_interested_[0-9a-f]{6}_[0-9]{6}$", still.Name);
    }

    [Theory]
    [InlineData("Hi {{1}}! Still keen?")]                       // missing {{2}}
    [InlineData("Hi {{1}}, {{2}} and {{3}} too")]               // extra {{3}}
    [InlineData("{{1}}, still interested in {{2}}?")]           // starts with a placeholder
    [InlineData("Still interested, {{1}}? See {{2}}")]          // ends with a placeholder
    public void Texts_meta_would_reject_are_refused(string body) =>
        Assert.Throws<TravelApp.Domain.Common.DomainException>(() => Make(TemplatePurpose.StillInterested, body));

    [Fact]
    public void Rendering_and_meta_verdicts()
    {
        var t = Make(TemplatePurpose.StillInterested);
        Assert.Equal("Hi Ayesha! Are you still interested in 5 Days in Hunza? Reply here and we'll help you plan your trip.", t.Render(["Ayesha", "5 Days in Hunza"]));
        t.Submitted("777", Now);
        Assert.Equal(TemplateStatus.Pending, t.Status);
        t.ApplyMetaStatus("REJECTED", "INVALID_FORMAT", Now);
        Assert.Equal((TemplateStatus.Rejected, "INVALID_FORMAT"), (t.Status, t.RejectionReason));
        t.ApplyMetaStatus("APPROVED", "NONE", Now);
        Assert.Equal((TemplateStatus.Approved, (string?)null), (t.Status, t.RejectionReason));
    }
}

public sealed class WhatsAppReviewFixTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("9198765432", "IN", "919198765432")]   // Indian mobile that starts with 91
    [InlineData("919876543210", "IN", "919876543210")] // already international
    [InlineData("6591234567", "SG", "6591234567")]     // international Singapore number
    [InlineData("65123456", "SG", "6565123456")]       // local Singapore landline starting with 65
    public void Country_code_lookalikes_are_told_apart_by_length(string input, string country, string expected) =>
        Assert.Equal(expected, WhatsAppLink.Normalize(input, country));

    [Fact]
    public void Finishing_keeps_the_turn_of_a_newer_message()
    {
        var chat = WhatsAppConversation.Start(Guid.NewGuid(), Guid.NewGuid(), "PK.1", null, null, Now);
        chat.RecordInbound("Hi", Now, Now);
        var handled = chat.LastInboundAt;
        chat.RecordInbound("Price?", Now.AddSeconds(9), Now);           // arrives while the assistant works
        chat.ScheduleAssistant(Now.AddSeconds(17));
        chat.AssistantDone(handled);
        Assert.Equal(Now.AddSeconds(17), chat.AssistantDueAt);          // still queued for the new message
        chat.AssistantDone(chat.LastInboundAt);
        Assert.Null(chat.AssistantDueAt);
    }

    [Fact]
    public void A_changed_template_text_becomes_a_new_draft_under_a_new_name()
    {
        var t = WhatsAppTemplate.Create(Guid.NewGuid(), Guid.NewGuid(), TemplatePurpose.StillInterested, "tp_still_interested_a", "en", null, Now);
        t.Submitted("1", Now);
        t.ApplyMetaStatus("APPROVED", null, Now);
        t.Replace("tp_still_interested_b", "Hello {{1}}! Still thinking about {{2}}? We're here to help.", Now);
        Assert.Equal(("tp_still_interested_b", TemplateStatus.Draft, (string?)null), (t.Name, t.Status, t.MetaTemplateId));
        Assert.Throws<TravelApp.Domain.Common.DomainException>(() => t.Replace("tp_still_interested_c", "No placeholders here.", Now));
        Assert.Equal("tp_still_interested_b", t.Name); // a refused text keeps the current name
    }
}
