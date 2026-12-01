using System.Net;

namespace ClaimTrack.Api.Tests.Integration;

public class LifecycleTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task Submit_returns_201_with_the_location_and_claim_number()
    {
        var response = await SendAsync(Claimant, HttpMethod.Post, "/claims", NewClaimBody());

        var body = await ReadAsync(response, HttpStatusCode.Created);
        Assert.Equal("Submitted", body.GetProperty("status").GetString());
        Assert.Matches(@"^CLM-MY-\d{4}-\d{6}$", body.GetProperty("claimNumber").GetString());
        Assert.Equal($"/api/v1/claims/{body.GetProperty("id").GetGuid()}", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task A_claim_goes_from_submitted_to_settled()
    {
        var id = await SubmitAsync(estimatedLoss: 5_000m);

        Assert.Equal("UnderReview", Status(await AssignAsync(id)));
        Assert.Equal(4_500m, (await SetReserveAsync(id, 4_500m)).GetProperty("reserveAmount").GetDecimal());
        var requestId = await RequestInformationAsync(id);
        Assert.Equal("AwaitingInformation", Status(await GetClaimAsync(id)));
        Assert.Equal("UnderReview", Status(await RespondAsync(id, requestId)));
        Assert.Equal("Approved", Status(await ApproveAsync(id, 4_200m)));
        await SettleAsync(id);

        var claim = await GetClaimAsync(id);
        Assert.Equal("Settled", Status(claim));
        Assert.Equal(5_000m, claim.GetProperty("estimatedLoss").GetDecimal());
        Assert.Equal(4_500m, claim.GetProperty("reserveAmount").GetDecimal());
        Assert.Equal(4_200m, claim.GetProperty("approvedAmount").GetDecimal());
        Assert.Equal(4_200m, claim.GetProperty("settledAmount").GetDecimal());
        Assert.Equal(Officer, claim.GetProperty("assignedOfficerId").GetGuid());
        Assert.Equal(7, claim.GetProperty("version").GetInt32());
        Assert.Equal(
            ["ClaimSubmitted", "ClaimAssigned", "ReserveSet", "InformationRequested", "InformationProvided",
                "ClaimApproved", "ClaimSettled"],
            claim.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("type").GetString()!));
        var request = Assert.Single(claim.GetProperty("informationRequests").EnumerateArray());
        Assert.Equal("Answered", request.GetProperty("status").GetString());
        Assert.Equal("Reference ABC.", request.GetProperty("response").GetString());
    }

    [Fact]
    public async Task An_action_returns_the_new_version_as_the_etag()
    {
        var id = await SubmitAsync();

        var response = await SendAsync(Officer, HttpMethod.Post, $"/claims/{id}/assign");

        var claim = await ReadAsync(response);
        Assert.Equal(2, claim.GetProperty("version").GetInt32());
        Assert.Equal("\"2\"", response.Headers.ETag?.Tag);
    }

    private static string? Status(System.Text.Json.JsonElement claim) => claim.GetProperty("status").GetString();
}
