using System.Text.Json;
using System.Text.Json.Nodes;
using ClaimTrack.Contracts;
using ClaimTrack.Worker.Messaging;

namespace ClaimTrack.Worker.Tests;

public class EnvelopeValidationTests
{
    public static TheoryData<string> Fields => new()
    {
        "eventId", "eventType", "occurredAt", "claimId", "claimNumber", "claimantId", "sequence", "data"
    };

    private static JsonObject ValidEnvelope() => JsonNode.Parse(TestEvents.Json(TestEvents.Envelope(
        ClaimEventTypes.ClaimApproved, new ClaimApprovedData(4500m, "MYR"))))!.AsObject();

    private static ClaimEventEnvelope? Parse(string json) =>
        JsonSerializer.Deserialize<ClaimEventEnvelope>(json, NotificationMessages.StrictJson);

    [Fact]
    public void Complete_envelope_is_accepted()
    {
        Assert.NotNull(Parse(ValidEnvelope().ToJsonString()));
    }

    [Theory]
    [MemberData(nameof(Fields))]
    public void Missing_field_is_rejected(string field)
    {
        var json = ValidEnvelope();
        Assert.True(json.Remove(field));

        Assert.Throws<JsonException>(() => Parse(json.ToJsonString()));
    }

    // "data" is not listed: it is a raw JSON element, so the serializer accepts null for it.
    // The handler rejects that case: see ClaimEventHandlerTests.
    [Theory]
    [InlineData("eventId")]
    [InlineData("eventType")]
    [InlineData("occurredAt")]
    [InlineData("claimId")]
    [InlineData("claimNumber")]
    [InlineData("claimantId")]
    [InlineData("sequence")]
    public void Null_field_is_rejected(string field)
    {
        var json = ValidEnvelope();
        json[field] = null;

        Assert.Throws<JsonException>(() => Parse(json.ToJsonString()));
    }
}
