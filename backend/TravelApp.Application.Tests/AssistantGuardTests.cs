using TravelApp.Application.Features.WhatsApp.Assistant;

namespace TravelApp.Application.Tests;

public sealed class AssistantGuardTests
{
    private const string Facts = "5 Days in Hunza, from 85,000 PKR per person. Khunjerab Pass at 4,693 m. Group of 2 in June 2027.";

    [Theory]
    [InlineData("It's PKR 85,000 per person.")]
    [InlineData("Only 85000 per person!")]
    [InlineData("That's 85k per person.")]
    [InlineData("We reach 4,693 m at Khunjerab.")]
    [InlineData("See you in June 2027!")]
    public void Amounts_from_the_facts_pass(string reply) => Assert.Empty(AssistantGuards.UnverifiedAmounts(reply, Facts));

    [Theory]
    [InlineData("Special price: PKR 75,000 per person!", "75,000")]
    [InlineData("For 2 people that's 170,000 in total.", "170,000")]
    [InlineData("Just 1.2 lakh for the family.", "1.2 lakh")]
    public void Invented_amounts_are_caught(string reply, string expected) =>
        Assert.Contains(expected, AssistantGuards.UnverifiedAmounts(reply, Facts));

    [Theory]
    [InlineData("I want a refund now", true)]
    [InlineData("mujhe paise wapas chahiye", true)]
    [InlineData("کیا میں انسان سے بات کر سکتا ہوں", true)]
    [InlineData("How cold is it in June?", false)]
    public void Handover_words(string text, bool expected) => Assert.Equal(expected, AssistantGuards.HandoverTrigger(text) is not null);

    [Fact]
    public void Booking_and_payment_always_need_a_person()
    {
        Assert.True(AssistantGuards.IntentNeedsPerson("booking"));
        Assert.True(AssistantGuards.IntentNeedsPerson("payment"));
        Assert.False(AssistantGuards.IntentNeedsPerson("pricing"));
    }

    [Fact]
    public void Model_answers_are_read_leniently()
    {
        var reply = AssistantReply.Parse("""{"reply":"Hi!","language":"English","intent":"greeting","tourId":"","handover":false,"handoverReason":"","confidence":0.9,"leadName":"","travelDates":"June","groupSize":2,"budget":"","pickupCity":"","summary":"Greeting.","optIn":false,"attachTourImage":false}""");
        Assert.NotNull(reply);
        Assert.Equal(2, reply.LeadUpdate().GroupSize);
        Assert.Equal("June", reply.LeadUpdate().Normalized().TravelDates);
        Assert.Null(reply.LeadUpdate().Normalized().Name);
        Assert.Null(AssistantReply.Parse("not json"));
    }
}

public sealed class AssistantFactsTests
{
    [Fact]
    public void Separated_amounts_in_the_year_range_are_still_checked()
    {
        Assert.Contains("2,000", AssistantGuards.UnverifiedAmounts("Jeep upgrade only USD 2,000 extra", "Tour from 85,000 PKR"));
        Assert.Empty(AssistantGuards.UnverifiedAmounts("See you in June 2027!", "Tour from 85,000 PKR"));
    }

    [Fact]
    public void Facts_hold_the_agency_data_but_not_the_instruction_examples()
    {
        var tour = TravelApp.Domain.Tours.Tour.Create(Guid.NewGuid(), "5 Days in Hunza", "Hunza", 5, 120000m, "PKR", "Day 1 Karimabad", [], null, DateTimeOffset.UtcNow);
        var context = new AssistantContext("Sunrise Tours", null, null, null, true, "Friendly", null, true, [tour], tour, null,
            new TravelApp.Domain.WhatsApp.WhatsAppLead(), null, []);
        var facts = AssistantPrompt.Facts(context);
        Assert.Contains("120,000", facts);
        Assert.DoesNotContain("85,000", facts);
        Assert.Contains("85,000", AssistantGuards.UnverifiedAmounts("Yeh tour 85,000 PKR per person hai", facts));
    }
}
