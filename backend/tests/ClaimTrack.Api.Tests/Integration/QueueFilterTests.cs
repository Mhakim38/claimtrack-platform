using System.Net;

namespace ClaimTrack.Api.Tests.Integration;

public class QueueFilterTests(ApiFixture api) : ApiTest(api)
{
    [Theory]
    [InlineData("status=99", "status")]
    [InlineData("status=1", "status")] // a number, even one that matches a status
    [InlineData("market=1", "market")]
    [InlineData("type=0", "type")]
    [InlineData("status=Submitted,UnderReview", "status")] // a list would silently filter on a combined value
    [InlineData("market=SG,MY", "market")]
    [InlineData("type=Motor,Property", "type")]
    [InlineData("page=10001", "page")]
    [InlineData("page=2147483647&pageSize=100", "page")]
    [InlineData("page=-1", "page")]
    [InlineData("pageSize=0", "pageSize")]
    public async Task A_filter_out_of_range_is_422(string query, string field)
    {
        var response = await SendAsync(Officer, HttpMethod.Get, $"/claims?{query}");

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, field);
    }

    [Theory]
    [InlineData("status=submitted&market=my&type=motor")] // names are case-insensitive
    [InlineData("page=10000&pageSize=100")] // the last page allowed
    public async Task A_filter_in_range_is_accepted(string query)
    {
        var response = await SendAsync(Officer, HttpMethod.Get, $"/claims?{query}");

        await ReadAsync(response);
    }
}
