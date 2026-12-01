using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimTrack.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>
/// Shared HTTP helpers. Every test creates its own claims; only the seeded users and policies
/// (read-only reference data with fixed ids, see DevSeeder) are relied on.
/// </summary>
[Collection(ApiCollection.Name)]
public abstract class ApiTest(ApiFixture api)
{
    protected static readonly Guid Claimant = DevSeeder.Ids.Aisyah;
    protected static readonly Guid OtherClaimant = DevSeeder.Ids.Daniel;
    protected static readonly Guid Officer = DevSeeder.Ids.Farid;
    protected static readonly Guid OtherOfficer = DevSeeder.Ids.Grace;
    protected static readonly Guid Manager = DevSeeder.Ids.MeiLing;

    /// <summary>Aisyah's motor policy: MY / MYR, sum insured 80,000.</summary>
    protected static readonly Guid MotorPolicy = DevSeeder.Ids.AisyahMotorMy;

    protected ApiFixture Api => api;

    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>Sends one request as the given user (null = no X-User-Id header).</summary>
    protected async Task<HttpResponseMessage> SendAsync(
        Guid? user, HttpMethod method, string path, object? body = null, string? ifMatch = null)
    {
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (user is { } id) request.Headers.Add("X-User-Id", id.ToString());
        if (ifMatch is not null) request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await api.CreateClient().SendAsync(request);
    }

    protected static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"Expected {(int)expected}, got {(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    protected static object NewClaimBody(Guid? policyId = null, decimal estimatedLoss = 1_000m, DateOnly? incidentDate = null) => new
    {
        policyId = policyId ?? MotorPolicy,
        incidentDate = incidentDate ?? Today,
        incidentLocation = "Test Street 1",
        description = "Integration test incident.",
        estimatedLoss,
    };

    protected async Task<Guid> SubmitAsync(Guid? claimant = null, Guid? policyId = null, decimal estimatedLoss = 1_000m)
    {
        var response = await SendAsync(claimant ?? Claimant, HttpMethod.Post, "/claims", NewClaimBody(policyId, estimatedLoss));
        return (await ReadAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    protected async Task<JsonElement> GetClaimAsync(Guid claimId, Guid? user = null) =>
        await ReadAsync(await SendAsync(user ?? Officer, HttpMethod.Get, $"/claims/{claimId}"));

    /// <summary>A refusal as RFC 7807, with a message for each of the named fields.</summary>
    protected static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, params string[] fields)
    {
        var problem = await ReadAsync(response, status);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        foreach (var field in fields)
            Assert.NotEmpty(problem.GetProperty("errors").GetProperty(field).EnumerateArray());
    }

    protected Task<List<OutboxMessage>> OutboxRowsAsync(Guid claimId) => Api.QueryAsync(db =>
        db.OutboxMessages.AsNoTracking().Where(m => m.ClaimId == claimId).OrderBy(m => m.OccurredAt).ToListAsync());

    // ---- Actions that are expected to succeed ------------------------------------------------------

    protected async Task<JsonElement> AssignAsync(Guid claimId) =>
        await ReadAsync(await SendAsync(Officer, HttpMethod.Post, $"/claims/{claimId}/assign"));

    protected async Task<JsonElement> SetReserveAsync(Guid claimId, decimal amount) =>
        await ReadAsync(await SendAsync(Officer, HttpMethod.Put, $"/claims/{claimId}/reserve", new { amount }));

    /// <summary>Returns the id of the new information request.</summary>
    protected async Task<Guid> RequestInformationAsync(Guid claimId)
    {
        var response = await SendAsync(Officer, HttpMethod.Post, $"/claims/{claimId}/information-requests",
            new { question = "Please send the report reference." });
        return (await ReadAsync(response)).GetProperty("informationRequests").EnumerateArray()
            .Single(r => r.GetProperty("status").GetString() == "Open").GetProperty("id").GetGuid();
    }

    protected async Task<JsonElement> RespondAsync(Guid claimId, Guid requestId) =>
        await ReadAsync(await SendAsync(Claimant, HttpMethod.Post,
            $"/claims/{claimId}/information-requests/{requestId}/response", new { response = "Reference ABC." }));

    protected async Task<JsonElement> ApproveAsync(Guid claimId, decimal amount) =>
        await ReadAsync(await SendAsync(Officer, HttpMethod.Post, $"/claims/{claimId}/approve", new { amount }));

    protected async Task<JsonElement> SettleAsync(Guid claimId) =>
        await ReadAsync(await SendAsync(Officer, HttpMethod.Post, $"/claims/{claimId}/settle"));

    protected async Task<JsonElement> RejectAsync(Guid claimId) =>
        await ReadAsync(await SendAsync(Officer, HttpMethod.Post, $"/claims/{claimId}/reject", new { reason = "Not covered." }));
}
