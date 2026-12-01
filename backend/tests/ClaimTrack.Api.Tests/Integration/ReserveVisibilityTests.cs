using System.Text.Json;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>The reserve is the insurer's internal estimate: staff see it, claimants never do.</summary>
public class ReserveVisibilityTests(ApiFixture api) : ApiTest(api)
{
    private const decimal Reserve = 6_543m;

    [Fact]
    public async Task A_claimant_sees_neither_the_reserve_nor_its_history()
    {
        var id = await ClaimWithReserveAsync();

        var claim = await GetClaimAsync(id, Claimant);

        AssertReserveHidden(claim);
    }

    [Fact]
    public async Task The_claim_returned_after_responding_hides_the_reserve_too()
    {
        var id = await ClaimWithReserveAsync();
        var requestId = await RequestInformationAsync(id);

        var claim = await RespondAsync(id, requestId);

        AssertReserveHidden(claim);
    }

    [Fact]
    public async Task A_claimants_list_does_not_carry_the_reserve()
    {
        await ClaimWithReserveAsync();

        var response = await SendAsync(Claimant, HttpMethod.Get, "/claims?pageSize=100");

        var list = await ReadAsync(response);
        Assert.DoesNotContain("reserve", list.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Staff_see_the_reserve_and_its_history(bool asManager)
    {
        var id = await ClaimWithReserveAsync();

        var claim = await GetClaimAsync(id, asManager ? Manager : OtherOfficer);

        Assert.Equal(Reserve, claim.GetProperty("reserveAmount").GetDecimal());
        Assert.Contains("ReserveSet", HistoryTypes(claim));
    }

    private async Task<Guid> ClaimWithReserveAsync()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        await SetReserveAsync(id, Reserve);
        return id;
    }

    private static void AssertReserveHidden(JsonElement claim)
    {
        Assert.Equal(JsonValueKind.Null, claim.GetProperty("reserveAmount").ValueKind);
        Assert.DoesNotContain("ReserveSet", HistoryTypes(claim));
        // Nor inside any free text, e.g. a history detail.
        Assert.DoesNotContain("6,543", claim.GetRawText());
    }

    private static IEnumerable<string?> HistoryTypes(JsonElement claim) =>
        claim.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("type").GetString());
}
