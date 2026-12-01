using System.Net;
using System.Text;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>A request that cannot be read is a 400 problem, never a 500 (docs/api-contract.md).</summary>
public class UnreadableRequestTests(ApiFixture api) : ApiTest(api)
{
    [Theory]
    [InlineData("{not json")]
    [InlineData("""{"estimatedLoss":"abc"}""")]
    [InlineData("""{"incidentDate":"2026-13-01"}""")]
    [InlineData("""{"policyId":"not-a-guid"}""")]
    [InlineData("""{"estimatedLoss":1e400}""")]
    [InlineData("")] // no body
    public async Task An_unreadable_claim_is_400(string json)
    {
        var response = await SendRawAsync(Claimant, HttpMethod.Post, "/claims", json);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("""{"amount":"abc"}""")]
    [InlineData("{")]
    [InlineData("")]
    public async Task An_unreadable_action_is_400_and_changes_nothing(string json)
    {
        var id = await SubmitAsync();
        await AssignAsync(id);

        var response = await SendRawAsync(Officer, HttpMethod.Post, $"/claims/{id}/approve", json);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(2, (await OutboxRowsAsync(id)).Count);
    }

    [Theory]
    [InlineData("page=abc")]
    [InlineData("pageSize=abc")]
    [InlineData("page=99999999999")] // does not fit an int
    public async Task An_unreadable_query_value_is_400(string query)
    {
        var response = await SendAsync(Officer, HttpMethod.Get, $"/claims?{query}");

        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
    }

    private Task<HttpResponseMessage> SendRawAsync(Guid user, HttpMethod method, string path, string json)
    {
        var request = new HttpRequestMessage(method, "/api/v1" + path)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-User-Id", user.ToString());
        return Api.CreateClient().SendAsync(request);
    }
}
