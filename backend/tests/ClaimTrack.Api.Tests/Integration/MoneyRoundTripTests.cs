using System.Text.Json;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>An amount must read the same in the action's response, on re-reading and in the published event.</summary>
public class MoneyRoundTripTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task Every_amount_is_identical_in_the_response_the_database_and_the_event()
    {
        var id = await SubmitAsync(estimatedLoss: 1_234.56m);
        await AssertAmountAsync(id, await GetClaimAsync(id), "estimatedLoss", "ClaimSubmitted", "estimatedLoss", 1_234.56m);

        await AssignAsync(id);
        await AssertAmountAsync(id, await SetReserveAsync(id, 99.99m), "reserveAmount", "ReserveSet", "amount", 99.99m);
        await AssertAmountAsync(id, await ApproveAsync(id, 0.01m), "approvedAmount", "ClaimApproved", "amount", 0.01m);
        await AssertAmountAsync(id, await SettleAsync(id), "settledAmount", "ClaimSettled", "amount", 0.01m);
    }

    private async Task AssertAmountAsync(
        Guid id, JsonElement response, string field, string eventType, string eventField, decimal expected)
    {
        var reread = await GetClaimAsync(id);
        var row = Assert.Single(await OutboxRowsAsync(id), r => r.EventType == eventType);
        var data = JsonDocument.Parse(row.Payload).RootElement.GetProperty("data");

        Assert.Equal(expected, response.GetProperty(field).GetDecimal());
        Assert.Equal(expected, reread.GetProperty(field).GetDecimal());
        Assert.Equal(expected, data.GetProperty(eventField).GetDecimal());
    }
}
