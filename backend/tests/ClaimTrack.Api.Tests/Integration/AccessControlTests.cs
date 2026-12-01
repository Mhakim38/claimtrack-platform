using System.Net;

namespace ClaimTrack.Api.Tests.Integration;

public class AccessControlTests(ApiFixture api) : ApiTest(api)
{
    /// <summary>Every officer-only action, with a body that would be valid.</summary>
    public static TheoryData<string, string> OfficerActions => new()
    {
        { "POST", "assign" },
        { "PUT", "reserve" },
        { "POST", "information-requests" },
        { "POST", "approve" },
        { "POST", "settle" },
        { "POST", "reject" },
    };

    private static readonly object ActionBody = new { amount = 100m, question = "Why?", reason = "No." };

    // ---- Who are you? ------------------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    [InlineData("99999999-0000-0000-0000-000000000099")] // well-formed, but nobody
    public async Task A_missing_or_unknown_identity_is_401(string? header)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/claims");
        if (header is not null) request.Headers.Add("X-User-Id", header);

        var response = await Api.CreateClient().SendAsync(request);

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    // ---- Claimant isolation ------------------------------------------------------------------------

    [Fact]
    public async Task Another_claimants_claim_is_404_to_read()
    {
        var id = await SubmitAsync(Claimant);

        var response = await SendAsync(OtherClaimant, HttpMethod.Get, $"/claims/{id}");

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Another_claimant_cannot_respond_and_gets_404()
    {
        var id = await SubmitAsync(Claimant);
        await AssignAsync(id);
        var requestId = await RequestInformationAsync(id);

        var response = await SendAsync(OtherClaimant, HttpMethod.Post,
            $"/claims/{id}/information-requests/{requestId}/response", new { response = "Not my claim." });

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
        var claim = await GetClaimAsync(id);
        Assert.Equal("AwaitingInformation", claim.GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_claimants_list_holds_only_their_own_claims()
    {
        var mine = await SubmitAsync(Claimant);

        var list = await ReadAsync(await SendAsync(OtherClaimant, HttpMethod.Get, "/claims?pageSize=100&assigned=any"));

        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), c => c.GetProperty("id").GetGuid() == mine);
        Assert.All(list.GetProperty("items").EnumerateArray(),
            c => Assert.Equal("Daniel Tan", c.GetProperty("claimantName").GetString()));
    }

    [Fact]
    public async Task Submitting_on_another_claimants_policy_is_422()
    {
        var response = await SendAsync(OtherClaimant, HttpMethod.Post, "/claims", NewClaimBody(MotorPolicy));

        var problem = await ReadAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.True(problem.GetProperty("errors").TryGetProperty("policyId", out _));
    }

    [Fact]
    public async Task A_claimant_gets_only_their_own_policies()
    {
        var policies = await ReadAsync(await SendAsync(OtherClaimant, HttpMethod.Get, "/policies"));

        var numbers = policies.EnumerateArray().Select(p => p.GetProperty("policyNumber").GetString()!).Order();
        Assert.Equal(["POL-HK-P-40001", "POL-SG-M-30001", "POL-TH-M-50001"], numbers);
    }

    // ---- Roles -------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(OfficerActions))]
    public async Task A_claimant_calling_an_officer_action_is_403(string method, string action)
    {
        var id = await SubmitAsync(Claimant);

        var response = await SendAsync(Claimant, new HttpMethod(method), $"/claims/{id}/{action}", ActionBody);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("/dashboard/workload")]
    [InlineData("/dashboard/exposure")]
    public async Task A_claimant_cannot_open_the_dashboards(string path)
    {
        var response = await SendAsync(Claimant, HttpMethod.Get, path);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(false, "GET", "/policies")]
    [InlineData(false, "GET", "/notifications")]
    [InlineData(false, "POST", "/claims")]
    [InlineData(false, "POST", "/claims/{id}/information-requests/{id}/response")]
    [InlineData(true, "GET", "/policies")]
    [InlineData(true, "GET", "/notifications")]
    [InlineData(true, "POST", "/claims")]
    [InlineData(true, "POST", "/claims/{id}/information-requests/{id}/response")]
    public async Task Staff_calling_a_claimant_endpoint_is_403(bool asManager, string method, string path)
    {
        var url = path.Replace("{id}", Guid.NewGuid().ToString());
        var body = method == "POST" ? NewClaimBody() : null;

        var response = await SendAsync(asManager ? Manager : Officer, new HttpMethod(method), url, body);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("/claims")]
    [InlineData("/dashboard/workload")]
    [InlineData("/dashboard/exposure")]
    public async Task A_manager_can_view_the_staff_screens(string path)
    {
        var response = await SendAsync(Manager, HttpMethod.Get, path);

        await ReadAsync(response);
    }

    [Fact]
    public async Task A_manager_can_view_any_claim()
    {
        var id = await SubmitAsync(Claimant);

        var claim = await GetClaimAsync(id, Manager);

        Assert.Equal(id, claim.GetProperty("id").GetGuid());
    }

    [Theory]
    [MemberData(nameof(OfficerActions))]
    public async Task A_manager_calling_an_action_is_403(string method, string action)
    {
        var id = await SubmitAsync(Claimant);

        var response = await SendAsync(Manager, new HttpMethod(method), $"/claims/{id}/{action}", ActionBody);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden);
        Assert.Equal("Submitted", (await GetClaimAsync(id)).GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("PUT", "reserve")]
    [InlineData("POST", "information-requests")]
    [InlineData("POST", "approve")]
    [InlineData("POST", "reject")]
    public async Task An_officer_who_is_not_assigned_is_403(string method, string action)
    {
        var id = await SubmitAsync(Claimant);
        await AssignAsync(id);

        var response = await SendAsync(OtherOfficer, new HttpMethod(method), $"/claims/{id}/{action}", ActionBody);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_officer_who_is_not_assigned_cannot_settle()
    {
        var id = await SubmitAsync(Claimant);
        await AssignAsync(id);
        await ApproveAsync(id, 100m);

        var response = await SendAsync(OtherOfficer, HttpMethod.Post, $"/claims/{id}/settle");

        await AssertProblemAsync(response, HttpStatusCode.Forbidden);
    }
}
