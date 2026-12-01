using System.Net;
using System.Text.Json;
using ClaimTrack.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>Each state change writes exactly one outbox row, shaped as docs/events.md describes.</summary>
public class OutboxTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task Submitting_writes_one_ClaimSubmitted_row()
    {
        var id = await SubmitAsync(estimatedLoss: 2_500m);

        var row = Assert.Single(await OutboxRowsAsync(id));

        var data = await AssertEnvelopeAsync(row, id, "ClaimSubmitted", sequence: 1);
        AssertFields(data, "market", "type", "currency", "estimatedLoss");
        Assert.Equal("MY", data.GetProperty("market").GetString());
        Assert.Equal("Motor", data.GetProperty("type").GetString());
        Assert.Equal("MYR", data.GetProperty("currency").GetString());
        Assert.Equal(2_500m, data.GetProperty("estimatedLoss").GetDecimal());
    }

    [Fact]
    public async Task Assigning_writes_one_ClaimAssigned_row()
    {
        var id = await SubmitAsync();

        var row = await OnlyNewRowAsync(id, () => AssignAsync(id));

        var data = await AssertEnvelopeAsync(row, id, "ClaimAssigned", sequence: 2);
        AssertFields(data, "officerId");
        Assert.Equal(Officer, data.GetProperty("officerId").GetGuid());
    }

    [Fact]
    public async Task Setting_the_reserve_writes_one_ReserveSet_row()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);

        var row = await OnlyNewRowAsync(id, () => SetReserveAsync(id, 750m));

        var data = await AssertEnvelopeAsync(row, id, "ReserveSet", sequence: 3);
        AssertMoney(data, 750m);
    }

    [Fact]
    public async Task Requesting_information_writes_one_InformationRequested_row()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        var requestId = Guid.Empty;

        var row = await OnlyNewRowAsync(id, async () => requestId = await RequestInformationAsync(id));

        var data = await AssertEnvelopeAsync(row, id, "InformationRequested", sequence: 3);
        AssertFields(data, "requestId", "question");
        Assert.Equal(requestId, data.GetProperty("requestId").GetGuid());
        Assert.Equal("Please send the report reference.", data.GetProperty("question").GetString());
    }

    [Fact]
    public async Task Responding_writes_one_InformationProvided_row()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        var requestId = await RequestInformationAsync(id);

        var row = await OnlyNewRowAsync(id, () => RespondAsync(id, requestId));

        var data = await AssertEnvelopeAsync(row, id, "InformationProvided", sequence: 4);
        AssertFields(data, "requestId");
        Assert.Equal(requestId, data.GetProperty("requestId").GetGuid());
    }

    [Fact]
    public async Task Approving_writes_one_ClaimApproved_row()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);

        var row = await OnlyNewRowAsync(id, () => ApproveAsync(id, 900m));

        var data = await AssertEnvelopeAsync(row, id, "ClaimApproved", sequence: 3);
        AssertMoney(data, 900m);
    }

    [Fact]
    public async Task Settling_writes_one_ClaimSettled_row()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        await ApproveAsync(id, 900m);

        var row = await OnlyNewRowAsync(id, () => SettleAsync(id));

        var data = await AssertEnvelopeAsync(row, id, "ClaimSettled", sequence: 4);
        AssertMoney(data, 900m);
    }

    [Fact]
    public async Task Rejecting_writes_one_ClaimRejected_row()
    {
        var id = await SubmitAsync();

        var row = await OnlyNewRowAsync(id, () => RejectAsync(id));

        var data = await AssertEnvelopeAsync(row, id, "ClaimRejected", sequence: 2);
        AssertFields(data, "reason");
        Assert.Equal("Not covered.", data.GetProperty("reason").GetString());
    }

    [Theory]
    [InlineData("settle", HttpStatusCode.Conflict)] // wrong status
    [InlineData("approve", HttpStatusCode.UnprocessableEntity)] // over the sum insured
    public async Task A_refused_action_writes_no_row(string action, HttpStatusCode expected)
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        var before = await OutboxRowsAsync(id);

        var response = await SendAsync(Officer, HttpMethod.Post, $"/claims/{id}/{action}", new { amount = 999_999m });

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(before.Count, (await OutboxRowsAsync(id)).Count);
    }

    /// <summary>
    /// Makes the outbox insert fail inside the database: if the claim change were saved separately, it would survive.
    /// </summary>
    [Fact]
    public async Task A_claim_change_is_rolled_back_when_its_outbox_row_cannot_be_written()
    {
        var id = await SubmitAsync();
        await SqlAsync("""
            CREATE FUNCTION claims.refuse_outbox() RETURNS trigger LANGUAGE plpgsql
                AS $$ BEGIN RAISE EXCEPTION 'outbox unavailable'; END $$;
            CREATE TRIGGER refuse_outbox BEFORE INSERT ON claims.outbox_messages
                FOR EACH ROW EXECUTE FUNCTION claims.refuse_outbox();
            """);
        HttpResponseMessage response;
        try
        {
            response = await SendAsync(Officer, HttpMethod.Post, $"/claims/{id}/assign");
        }
        finally
        {
            await SqlAsync("DROP FUNCTION claims.refuse_outbox() CASCADE;");
        }

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var claim = await GetClaimAsync(id);
        Assert.Equal("Submitted", claim.GetProperty("status").GetString());
        Assert.Equal(1, claim.GetProperty("version").GetInt32());
        Assert.Equal(1, claim.GetProperty("history").GetArrayLength());
        Assert.Single(await OutboxRowsAsync(id));
    }

    private Task<int> SqlAsync(string sql) => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync(sql));

    /// <summary>Runs one action and returns the single row it added.</summary>
    private async Task<OutboxMessage> OnlyNewRowAsync(Guid claimId, Func<Task> action)
    {
        var before = (await OutboxRowsAsync(claimId)).Select(r => r.Id).ToHashSet();
        await action();
        return Assert.Single(await OutboxRowsAsync(claimId), r => !before.Contains(r.Id));
    }

    /// <summary>Checks the row and its envelope against the claim; returns the envelope's data.</summary>
    private async Task<JsonElement> AssertEnvelopeAsync(OutboxMessage row, Guid claimId, string eventType, int sequence)
    {
        var claim = await GetClaimAsync(claimId);
        var envelope = JsonDocument.Parse(row.Payload).RootElement;

        Assert.Equal(eventType, row.EventType);
        Assert.Null(row.SentAt);
        AssertFields(envelope,
            "eventId", "eventType", "occurredAt", "claimId", "claimNumber", "claimantId", "sequence", "data");
        Assert.Equal(row.Id, envelope.GetProperty("eventId").GetGuid());
        Assert.Equal(eventType, envelope.GetProperty("eventType").GetString());
        var occurredAt = envelope.GetProperty("occurredAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, occurredAt.Offset);
        // Postgres keeps microseconds, the JSON keeps .NET's 100 ns ticks.
        Assert.Equal(row.OccurredAt, occurredAt, TimeSpan.FromMilliseconds(1));
        Assert.Equal(claimId, envelope.GetProperty("claimId").GetGuid());
        Assert.Equal(claim.GetProperty("claimNumber").GetString(), envelope.GetProperty("claimNumber").GetString());
        Assert.Equal(Claimant, envelope.GetProperty("claimantId").GetGuid());
        Assert.Equal(sequence, envelope.GetProperty("sequence").GetInt32());
        Assert.Equal(sequence, claim.GetProperty("version").GetInt32()); // sequence = version after the change
        return envelope.GetProperty("data");
    }

    /// <summary>Exactly these properties, spelled exactly like this.</summary>
    private static void AssertFields(JsonElement element, params string[] names) =>
        Assert.Equal(names.Order(), element.EnumerateObject().Select(p => p.Name).Order());

    private static void AssertMoney(JsonElement data, decimal amount)
    {
        AssertFields(data, "amount", "currency");
        Assert.Equal(amount, data.GetProperty("amount").GetDecimal());
        Assert.Equal("MYR", data.GetProperty("currency").GetString());
    }
}
