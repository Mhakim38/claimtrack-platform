using System.Net;
using ClaimTrack.Api.Persistence;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>The error table in docs/api-contract.md: 409 for state, 422 for values, as problem+json.</summary>
public class ErrorResponseTests(ApiFixture api) : ApiTest(api)
{
    // ---- 409 ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData("settle")] // not approved yet
    [InlineData("assign")] // already assigned
    public async Task An_action_the_status_does_not_allow_is_409(string action)
    {
        var id = await SubmitAsync();
        await AssignAsync(id);

        var response = await SendAsync(Officer, HttpMethod.Post, $"/claims/{id}/{action}");

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_second_open_information_request_is_409()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        await RequestInformationAsync(id);

        var response = await SendAsync(Officer, HttpMethod.Post, $"/claims/{id}/information-requests",
            new { question = "Another one?" });

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Responding_after_the_claim_was_rejected_is_409()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        var requestId = await RequestInformationAsync(id);
        await RejectAsync(id);

        var response = await SendAsync(Claimant, HttpMethod.Post,
            $"/claims/{id}/information-requests/{requestId}/response", new { response = "Too late." });

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal("Rejected", (await GetClaimAsync(id)).GetProperty("status").GetString());
        Assert.Equal(4, (await OutboxRowsAsync(id)).Count); // submit, assign, request, reject
    }

    [Theory]
    [InlineData("1")]
    [InlineData("\"1\"")]
    public async Task A_stale_If_Match_is_409_and_changes_nothing(string ifMatch)
    {
        var id = await SubmitAsync();
        await AssignAsync(id); // now version 2

        var response = await SendAsync(Officer, HttpMethod.Put, $"/claims/{id}/reserve", new { amount = 5m }, ifMatch);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(2, (await GetClaimAsync(id)).GetProperty("version").GetInt32());
        Assert.Equal(2, (await OutboxRowsAsync(id)).Count);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("\"2\"")]
    public async Task A_current_If_Match_is_accepted(string ifMatch)
    {
        var id = await SubmitAsync();
        await AssignAsync(id);

        var response = await SendAsync(Officer, HttpMethod.Put, $"/claims/{id}/reserve", new { amount = 5m }, ifMatch);

        await ReadAsync(response);
    }

    // ---- 422 ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData("PUT", "reserve", "{\"amount\":-1}", "amount")]
    [InlineData("PUT", "reserve", "{}", "amount")]
    [InlineData("POST", "approve", "{\"amount\":0}", "amount")]
    [InlineData("POST", "approve", "{\"amount\":80000.01}", "amount")] // sum insured is 80,000
    [InlineData("POST", "approve", "{}", "amount")]
    [InlineData("POST", "information-requests", "{\"question\":\"  \"}", "question")]
    [InlineData("POST", "reject", "{}", "reason")]
    public async Task A_bad_action_value_is_422_naming_the_field(string method, string action, string json, string field)
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        var body = System.Text.Json.JsonDocument.Parse(json).RootElement;

        var response = await SendAsync(Officer, new HttpMethod(method), $"/claims/{id}/{action}", body);

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, field);
    }

    [Fact]
    public async Task An_empty_claimant_response_is_422()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        var requestId = await RequestInformationAsync(id);

        var response = await SendAsync(Claimant, HttpMethod.Post,
            $"/claims/{id}/information-requests/{requestId}/response", new { response = "" });

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "response");
    }

    [Theory]
    [InlineData(0, 0, "estimatedLoss")]
    [InlineData(-5, 0, "estimatedLoss")]
    [InlineData(100, 2, "incidentDate")] // two days ahead of UTC
    [InlineData(100, -301, "incidentDate")] // the day before cover starts
    public async Task A_bad_claim_value_is_422_naming_the_field(int loss, int dayOffset, string field)
    {
        var body = NewClaimBody(estimatedLoss: loss, incidentDate: Today.AddDays(dayOffset));

        var response = await SendAsync(Claimant, HttpMethod.Post, "/claims", body);

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, field);
    }

    [Fact]
    public async Task An_empty_claim_lists_every_missing_field()
    {
        var response = await SendAsync(Claimant, HttpMethod.Post, "/claims", new { });

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "policyId", "incidentDate", "estimatedLoss");
    }

    [Fact]
    public async Task A_claim_on_an_expired_policy_is_422()
    {
        var body = NewClaimBody(DevSeeder.Ids.DanielMotorThExpired);

        var response = await SendAsync(OtherClaimant, HttpMethod.Post, "/claims", body);

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "incidentDate");
    }

    [Theory]
    [InlineData("status=Nope", "status")]
    [InlineData("market=XX", "market")]
    [InlineData("type=Boat", "type")]
    [InlineData("assigned=them", "assigned")]
    [InlineData("pageSize=101", "pageSize")]
    [InlineData("page=0", "page")]
    public async Task A_bad_queue_filter_is_422(string query, string field)
    {
        var response = await SendAsync(Officer, HttpMethod.Get, $"/claims?{query}");

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, field);
    }
}
