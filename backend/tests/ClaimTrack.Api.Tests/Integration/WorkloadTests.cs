using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>
/// GET /dashboard/workload. Like the exposure tests, these compare before and after. Ages are made by
/// back-dating rows, since the API always stamps "now".
/// </summary>
public class WorkloadTests(ApiFixture api) : ApiTest(api)
{
    private sealed record Counts(
        int UnderReview, int AwaitingInformation, int Approved, int OpenTotal, int SettledLast30Days, int RejectedLast30Days);

    [Fact]
    public async Task Open_claims_are_counted_by_status_for_the_assigned_officer()
    {
        var start = await CountsAsync();

        var underReview = await SubmitAsync();
        await AssignAsync(underReview);
        var awaiting = await SubmitAsync();
        await AssignAsync(awaiting);
        await RequestInformationAsync(awaiting);
        var approved = await SubmitAsync();
        await AssignAsync(approved);
        await ApproveAsync(approved, 10m);

        Assert.Equal(start with
        {
            UnderReview = start.UnderReview + 1,
            AwaitingInformation = start.AwaitingInformation + 1,
            Approved = start.Approved + 1,
            OpenTotal = start.OpenTotal + 3,
        }, await CountsAsync());
    }

    [Theory]
    [InlineData(29, 1)]
    [InlineData(31, 0)]
    public async Task Closed_claims_count_only_for_30_days(int closedDaysAgo, int counted)
    {
        var start = await CountsAsync();
        var settled = await SubmitAsync();
        await AssignAsync(settled);
        await ApproveAsync(settled, 10m);
        await SettleAsync(settled);
        var rejected = await SubmitAsync();
        await RejectAsync(rejected); // while unassigned: it becomes the rejecting officer's

        var closedAt = DateTimeOffset.UtcNow.AddDays(-closedDaysAgo);
        await Api.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE claims.claims SET updated_at = {closedAt} WHERE id IN ({settled}, {rejected})"));

        Assert.Equal(start with
        {
            SettledLast30Days = start.SettledLast30Days + counted,
            RejectedLast30Days = start.RejectedLast30Days + counted,
        }, await CountsAsync());
    }

    [Fact]
    public async Task A_submitted_claim_is_reported_as_unassigned_with_its_age()
    {
        var before = (await WorkloadAsync()).GetProperty("unassigned").GetInt32();
        var id = await SubmitAsync();
        await BackdateSubmissionAsync(id, days: 500);
        try
        {
            var workload = await WorkloadAsync();

            Assert.Equal(before + 1, workload.GetProperty("unassigned").GetInt32());
            Assert.Equal(500, workload.GetProperty("oldestUnassignedDays").GetInt32());
        }
        finally
        {
            await RejectAsync(id); // leave no ancient claim behind, even if an assertion failed
        }
    }

    [Fact]
    public async Task The_oldest_open_claim_sets_the_officers_age()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        await BackdateSubmissionAsync(id, days: 400);
        try
        {
            var row = OfficerRow(await WorkloadAsync());

            Assert.Equal(400, row.GetProperty("oldestOpenDays").GetInt32());
        }
        finally
        {
            await RejectAsync(id); // leave no ancient claim behind, even if an assertion failed
        }
    }

    private Task<int> BackdateSubmissionAsync(Guid id, int days)
    {
        var submittedAt = DateTimeOffset.UtcNow.AddDays(-days);
        return Api.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE claims.claims SET submitted_at = {submittedAt} WHERE id = {id}"));
    }

    private async Task<JsonElement> WorkloadAsync() =>
        await ReadAsync(await SendAsync(Manager, HttpMethod.Get, "/dashboard/workload"));

    private static JsonElement OfficerRow(JsonElement workload) =>
        workload.GetProperty("officers").EnumerateArray().Single(o => o.GetProperty("officerId").GetGuid() == Officer);

    private async Task<Counts> CountsAsync()
    {
        var row = OfficerRow(await WorkloadAsync());
        int Get(string name) => row.GetProperty(name).GetInt32();
        return new Counts(Get("underReview"), Get("awaitingInformation"), Get("approved"), Get("openTotal"),
            Get("settledLast30Days"), Get("rejectedLast30Days"));
    }
}
