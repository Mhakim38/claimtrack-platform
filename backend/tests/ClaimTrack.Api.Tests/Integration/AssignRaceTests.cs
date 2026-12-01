using System.Net;
using Npgsql;

namespace ClaimTrack.Api.Tests.Integration;

public class AssignRaceTests(ApiFixture api) : ApiTest(api)
{
    /// <summary>
    /// Forces the real race: the test locks the claim row, so both requests read the claim as Submitted and
    /// then queue up to write it. On release only the first write matches the version it read.
    /// </summary>
    [Fact]
    public async Task Of_two_officers_assigning_at_once_one_wins_and_one_gets_409()
    {
        var id = await SubmitAsync();

        await using var connection = new NpgsqlConnection(Api.ConnectionString);
        await connection.OpenAsync();
        await using var rowLock = await connection.BeginTransactionAsync();
        await using (var select = new NpgsqlCommand("SELECT 1 FROM claims.claims WHERE id = $1 FOR UPDATE", connection, rowLock))
        {
            select.Parameters.AddWithValue(id);
            await select.ExecuteScalarAsync();
        }

        var first = SendAsync(Officer, HttpMethod.Post, $"/claims/{id}/assign");
        var second = SendAsync(OtherOfficer, HttpMethod.Post, $"/claims/{id}/assign");
        await WaitForBlockedWritersAsync(2);
        await rowLock.RollbackAsync();
        var responses = await Task.WhenAll(first, second);

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(r => r.StatusCode).Order());
        // The loser got past the status check and was stopped by the version token on save.
        var loser = await ReadAsync(responses.Single(r => !r.IsSuccessStatusCode), HttpStatusCode.Conflict);
        Assert.Equal("Concurrency conflict", loser.GetProperty("title").GetString());
        var winner = await ReadAsync(responses.Single(r => r.IsSuccessStatusCode));
        var claim = await GetClaimAsync(id);
        Assert.Equal(winner.GetProperty("assignedOfficerId").GetGuid(), claim.GetProperty("assignedOfficerId").GetGuid());
        Assert.Equal(2, claim.GetProperty("version").GetInt32());
        Assert.Equal(2, claim.GetProperty("history").GetArrayLength()); // submitted + one assignment
        Assert.Equal(2, (await OutboxRowsAsync(id)).Count); // the loser published nothing
    }

    private async Task WaitForBlockedWritersAsync(int expected)
    {
        await using var connection = new NpgsqlConnection(Api.ConnectionString);
        await connection.OpenAsync();
        await using var count = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", connection);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while ((long)(await count.ExecuteScalarAsync(timeout.Token))! < expected)
            await Task.Delay(50, timeout.Token);
    }
}
