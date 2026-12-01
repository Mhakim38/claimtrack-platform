using System.Text.Json;
using ClaimTrack.Api.Persistence;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>
/// What the officer's work queue (GET /claims) actually returns, not just that a filter is accepted.
/// Other tests leave claims behind, so these check "contains / doesn't contain" for the claims they create,
/// check every returned item against the filter, and compare counts before and after.
/// </summary>
public class QueueResultTests(ApiFixture api) : ApiTest(api)
{
    private const string OfficerName = "Farid Ismail";

    [Fact]
    public async Task Assigned_me_and_unassigned_split_the_queue()
    {
        var unassigned = await SubmitAsync();
        var mine = await SubmitAsync();
        await AssignAsync(mine);

        var assignedToMe = await QueueAsync("assigned=me");
        Assert.Contains(mine, Ids(assignedToMe));
        Assert.DoesNotContain(unassigned, Ids(assignedToMe));
        Assert.All(Items(assignedToMe), i => Assert.Equal(OfficerName, i.GetProperty("assignedOfficerName").GetString()));

        var notAssigned = await QueueAsync("assigned=unassigned");
        Assert.Contains(unassigned, Ids(notAssigned));
        Assert.DoesNotContain(mine, Ids(notAssigned));
        Assert.All(Items(notAssigned), i => Assert.Equal(JsonValueKind.Null, i.GetProperty("assignedOfficerName").ValueKind));
    }

    [Fact]
    public async Task Status_market_and_type_filters_return_only_matching_claims()
    {
        var motorMy = await SubmitAsync(); // Submitted, MY, Motor
        var propertyId = await SubmitAsync(policyId: DevSeeder.Ids.AisyahPropertyId); // Submitted, ID, Property
        var underReview = await SubmitAsync();
        await AssignAsync(underReview);

        var byStatus = await QueueAsync("status=UnderReview");
        Assert.Contains(underReview, Ids(byStatus));
        Assert.DoesNotContain(motorMy, Ids(byStatus));
        AssertEvery(byStatus, "status", "UnderReview");

        var byMarket = await QueueAsync("market=ID");
        Assert.Contains(propertyId, Ids(byMarket));
        Assert.DoesNotContain(motorMy, Ids(byMarket));
        AssertEvery(byMarket, "market", "ID");

        var byType = await QueueAsync("type=Property");
        Assert.Contains(propertyId, Ids(byType));
        Assert.DoesNotContain(motorMy, Ids(byType));
        AssertEvery(byType, "type", "Property");

        var combined = await QueueAsync("status=Submitted&market=ID&type=Property");
        Assert.Contains(propertyId, Ids(combined));
        Assert.DoesNotContain(motorMy, Ids(combined));
        Assert.DoesNotContain(underReview, Ids(combined));
        AssertEvery(combined, "status", "Submitted");
        AssertEvery(combined, "market", "ID");
        AssertEvery(combined, "type", "Property");
    }

    [Fact]
    public async Task Paging_returns_newest_first_with_the_full_total()
    {
        // Daniel's own list (claimant view) keeps the numbers small and predictable.
        var before = (await QueueAsync("pageSize=1", OtherClaimant)).GetProperty("totalCount").GetInt32();
        var oldest = await SubmitAsync(OtherClaimant, DevSeeder.Ids.DanielMotorSg);
        var middle = await SubmitAsync(OtherClaimant, DevSeeder.Ids.DanielMotorSg);
        var newest = await SubmitAsync(OtherClaimant, DevSeeder.Ids.DanielMotorSg);

        var page1 = await QueueAsync("pageSize=1&page=1", OtherClaimant);
        var page2 = await QueueAsync("pageSize=1&page=2", OtherClaimant);
        var page3 = await QueueAsync("pageSize=1&page=3", OtherClaimant);

        Assert.Equal(before + 3, page1.GetProperty("totalCount").GetInt32());
        Assert.Equal(before + 3, page2.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, page1.GetProperty("pageSize").GetInt32());
        Assert.Equal(2, page2.GetProperty("page").GetInt32());
        Assert.Equal([newest], Ids(page1));
        Assert.Equal([middle], Ids(page2));
        Assert.Equal([oldest], Ids(page3));
    }

    [Fact]
    public async Task The_whole_queue_is_ordered_newest_first()
    {
        await SubmitAsync();
        await SubmitAsync();

        var submittedAt = Items(await QueueAsync("pageSize=100"))
            .Select(i => i.GetProperty("submittedAt").GetDateTimeOffset())
            .ToList();

        Assert.True(submittedAt.Count >= 2);
        Assert.Equal(submittedAt.OrderByDescending(t => t), submittedAt);
    }

    /// <summary>One page of GET /claims. Without an explicit pageSize, asks for the maximum (100), newest first.</summary>
    private async Task<JsonElement> QueueAsync(string query, Guid? user = null)
    {
        if (!query.Contains("pageSize=")) query += "&pageSize=100";
        return await ReadAsync(await SendAsync(user ?? Officer, HttpMethod.Get, $"/claims?{query}"));
    }

    private static IEnumerable<JsonElement> Items(JsonElement page) => page.GetProperty("items").EnumerateArray();

    private static List<Guid> Ids(JsonElement page) => Items(page).Select(i => i.GetProperty("id").GetGuid()).ToList();

    private static void AssertEvery(JsonElement page, string property, string expected)
    {
        Assert.NotEmpty(Items(page));
        Assert.All(Items(page), i => Assert.Equal(expected, i.GetProperty(property).GetString()));
    }
}
