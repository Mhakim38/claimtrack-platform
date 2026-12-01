using System.Text.Json;
using ClaimTrack.Contracts;
using ClaimTrack.Worker.Messaging;

namespace ClaimTrack.Worker.Tests;

public class NotificationMessagesTests
{
    public static TheoryData<string, object, string> NotifiedEvents => new()
    {
        {
            ClaimEventTypes.ClaimSubmitted,
            new ClaimSubmittedData("MY", "Motor", "MYR", 5000m),
            "We have received your claim CLM-MY-2026-000123."
        },
        {
            ClaimEventTypes.ClaimAssigned,
            new ClaimAssignedData(Guid.NewGuid()),
            "A claims officer has been assigned to your claim CLM-MY-2026-000123."
        },
        {
            ClaimEventTypes.InformationRequested,
            new InformationRequestedData(Guid.NewGuid(), "Where was the car parked?"),
            "We need more information for your claim CLM-MY-2026-000123: Where was the car parked?"
        },
        {
            ClaimEventTypes.InformationProvided,
            new InformationProvidedData(Guid.NewGuid()),
            "Thank you, we have received your response for claim CLM-MY-2026-000123."
        },
        {
            ClaimEventTypes.ClaimApproved,
            new ClaimApprovedData(4500m, "MYR"),
            "Your claim CLM-MY-2026-000123 has been approved for MYR 4,500.00."
        },
        {
            ClaimEventTypes.ClaimSettled,
            new ClaimSettledData(1234567.5m, "IDR"),
            "Your claim CLM-MY-2026-000123 has been settled for IDR 1,234,567.50."
        },
        {
            ClaimEventTypes.ClaimRejected,
            new ClaimRejectedData("Outside the policy period."),
            "Your claim CLM-MY-2026-000123 has been rejected. Reason: Outside the policy period."
        }
    };

    [Theory]
    [MemberData(nameof(NotifiedEvents))]
    public void Writes_the_claimant_message(string eventType, object data, string expected)
    {
        Assert.Equal(expected, NotificationMessages.For(TestEvents.Envelope(eventType, data)));
    }

    [Fact]
    public void Reserve_changes_produce_no_message()
    {
        var envelope = TestEvents.Envelope(ClaimEventTypes.ReserveSet, new ReserveSetData(3000m, "MYR"));

        Assert.Null(NotificationMessages.For(envelope));
    }

    [Fact]
    public void Unknown_event_type_is_rejected()
    {
        var envelope = TestEvents.Envelope("SomethingElse", new { });

        Assert.Throws<JsonException>(() => NotificationMessages.For(envelope));
    }

    [Theory]
    [InlineData(ClaimEventTypes.ClaimApproved, """{ "currency": "MYR" }""")]
    [InlineData(ClaimEventTypes.ClaimApproved, """{ "amount": 4500 }""")]
    [InlineData(ClaimEventTypes.ClaimApproved, """{ "amount": null, "currency": "MYR" }""")]
    [InlineData(ClaimEventTypes.ClaimSettled, """{ "amount": 4500, "currency": null }""")]
    [InlineData(ClaimEventTypes.InformationRequested, """{ "requestId": "11111111-1111-1111-1111-111111111111" }""")]
    [InlineData(ClaimEventTypes.ClaimRejected, """{ "reason": null }""")]
    [InlineData(ClaimEventTypes.ClaimRejected, "null")]
    public void Payload_with_missing_or_null_fields_is_rejected(string eventType, string data)
    {
        var envelope = TestEvents.Envelope(eventType, JsonSerializer.Deserialize<JsonElement>(data));

        Assert.Throws<JsonException>(() => NotificationMessages.For(envelope));
    }
}
