using System.Text.Json;
using ClaimTrack.Api.Persistence;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>
/// Outstanding liability follows the table in docs/domain.md. Other tests leave claims behind, so these
/// compare the dashboard before and after (tests in the collection never run in parallel).
/// </summary>
public class ExposureTests(ApiFixture api) : ApiTest(api)
{
    private sealed record Exposure(decimal Outstanding, int OpenCount);

    [Fact]
    public async Task Outstanding_follows_the_claim_through_its_statuses()
    {
        var start = await ExposureAsync("MYR");

        var id = await SubmitAsync(estimatedLoss: 1_000m);
        await AssertAddedAsync(start, 1_000m, 1); // Submitted: estimated loss

        await AssignAsync(id);
        await AssertAddedAsync(start, 1_000m, 1); // UnderReview: reserve starts at the estimate

        await SetReserveAsync(id, 800m);
        await AssertAddedAsync(start, 800m, 1); // UnderReview: reserve

        var requestId = await RequestInformationAsync(id);
        await AssertAddedAsync(start, 800m, 1); // AwaitingInformation: reserve

        await RespondAsync(id, requestId);
        await ApproveAsync(id, 700m);
        await AssertAddedAsync(start, 700m, 1); // Approved: approved amount

        await SettleAsync(id);
        await AssertAddedAsync(start, 0m, 0); // Settled: nothing
    }

    [Fact]
    public async Task A_rejected_claim_adds_nothing()
    {
        var start = await ExposureAsync("MYR");
        var id = await SubmitAsync(estimatedLoss: 1_000m);

        await RejectAsync(id);

        await AssertAddedAsync(start, 0m, 0);
    }

    [Fact]
    public async Task Each_currency_is_totalled_separately()
    {
        var myr = await ExposureAsync("MYR");
        var idr = await ExposureAsync("IDR");

        await SubmitAsync(estimatedLoss: 100m);
        await SubmitAsync(policyId: DevSeeder.Ids.AisyahPropertyId, estimatedLoss: 5_000_000m);

        Assert.Equal(new Exposure(myr.Outstanding + 100m, myr.OpenCount + 1), await ExposureAsync("MYR"));
        Assert.Equal(new Exposure(idr.Outstanding + 5_000_000m, idr.OpenCount + 1), await ExposureAsync("IDR"));
    }

    [Theory]
    [InlineData("byMarket", "market")]
    [InlineData("byType", "type")]
    public async Task Each_breakdown_adds_up_to_the_currency_total(string breakdown, string key)
    {
        await SubmitAsync(estimatedLoss: 100m);

        var currencies = await ReadAsync(await SendAsync(Manager, HttpMethod.Get, "/dashboard/exposure"));

        Assert.All(currencies.EnumerateArray(), currency =>
        {
            var parts = currency.GetProperty(breakdown).EnumerateArray().ToList();
            Assert.All(parts, p => Assert.False(string.IsNullOrEmpty(p.GetProperty(key).GetString())));
            Assert.Equal(currency.GetProperty("outstanding").GetDecimal(), parts.Sum(p => p.GetProperty("outstanding").GetDecimal()));
            Assert.Equal(currency.GetProperty("openCount").GetInt32(), parts.Sum(p => p.GetProperty("openCount").GetInt32()));
        });
    }

    private async Task AssertAddedAsync(Exposure start, decimal outstanding, int openCount) =>
        Assert.Equal(new Exposure(start.Outstanding + outstanding, start.OpenCount + openCount), await ExposureAsync("MYR"));

    private async Task<Exposure> ExposureAsync(string currency)
    {
        var all = await ReadAsync(await SendAsync(Officer, HttpMethod.Get, "/dashboard/exposure"));
        var row = all.EnumerateArray().SingleOrDefault(c => c.GetProperty("currency").GetString() == currency);
        return row.ValueKind == JsonValueKind.Undefined
            ? new Exposure(0m, 0)
            : new Exposure(row.GetProperty("outstanding").GetDecimal(), row.GetProperty("openCount").GetInt32());
    }
}
