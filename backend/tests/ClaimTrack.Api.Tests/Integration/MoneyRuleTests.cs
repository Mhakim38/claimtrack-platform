using System.Net;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>Amounts have at most 2 decimals and a maximum (docs/domain.md, "Money").</summary>
public class MoneyRuleTests(ApiFixture api) : ApiTest(api)
{
    [Theory]
    [InlineData("0.001")]
    [InlineData("1000.005")]
    [InlineData("1000000000000")] // one cent above the maximum
    [InlineData("100000000000000000")] // would overflow the database column
    public async Task A_loss_estimate_that_cannot_be_stored_exactly_is_422(string estimatedLoss)
    {
        var body = NewClaimBody(estimatedLoss: decimal.Parse(estimatedLoss, System.Globalization.CultureInfo.InvariantCulture));

        var response = await SendAsync(Claimant, HttpMethod.Post, "/claims", body);

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "estimatedLoss");
    }

    [Fact]
    public async Task The_largest_allowed_loss_estimate_is_kept_exactly()
    {
        var id = await SubmitAsync(estimatedLoss: 999_999_999_999.99m);

        var claim = await GetClaimAsync(id);

        Assert.Equal(999_999_999_999.99m, claim.GetProperty("estimatedLoss").GetDecimal());
    }

    [Theory]
    [InlineData("PUT", "reserve", "99.999")]
    [InlineData("POST", "approve", "0.001")]
    [InlineData("POST", "approve", "10.005")]
    public async Task An_amount_with_more_than_2_decimals_is_422_and_changes_nothing(string method, string action, string amount)
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        var body = new { amount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture) };

        var response = await SendAsync(Officer, new HttpMethod(method), $"/claims/{id}/{action}", body);

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "amount");
        var claim = await GetClaimAsync(id);
        Assert.Equal("UnderReview", claim.GetProperty("status").GetString());
        Assert.Equal(2, claim.GetProperty("version").GetInt32());
        Assert.Equal(2, (await OutboxRowsAsync(id)).Count);
    }

    [Fact]
    public async Task The_audit_text_shows_amounts_with_2_decimals()
    {
        var id = await SubmitAsync(estimatedLoss: 1_500m);
        await AssignAsync(id);

        var claim = await ApproveAsync(id, 1_200.5m);

        var details = claim.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("detail").GetString()).ToList();
        Assert.Contains("Claim submitted, estimated loss 1,500.00 MYR", details);
        Assert.Contains("Approved for 1,200.50 MYR", details);
    }
}
