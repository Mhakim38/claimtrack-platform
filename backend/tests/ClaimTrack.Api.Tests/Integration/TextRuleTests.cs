using System.Net;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>Free text: at most 2000 characters and no NUL character (Postgres cannot store it).</summary>
public class TextRuleTests(ApiFixture api) : ApiTest(api)
{
    public static TheoryData<string> BadTexts => new() { "bad\0text", new string('x', 2001) };

    [Theory]
    [MemberData(nameof(BadTexts))]
    public async Task A_bad_incident_location_is_422(string text)
    {
        var body = new
        {
            policyId = MotorPolicy, incidentDate = Today, incidentLocation = text, description = "Fine.", estimatedLoss = 10m,
        };

        var response = await SendAsync(Claimant, HttpMethod.Post, "/claims", body);

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "incidentLocation");
    }

    [Theory]
    [MemberData(nameof(BadTexts))]
    public async Task A_bad_description_is_422(string text)
    {
        var body = new
        {
            policyId = MotorPolicy, incidentDate = Today, incidentLocation = "Fine.", description = text, estimatedLoss = 10m,
        };

        var response = await SendAsync(Claimant, HttpMethod.Post, "/claims", body);

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "description");
    }

    [Theory]
    [MemberData(nameof(BadTexts))]
    public async Task A_bad_question_or_reason_is_422(string text)
    {
        var id = await SubmitAsync();
        await AssignAsync(id);

        var question = await SendAsync(Officer, HttpMethod.Post, $"/claims/{id}/information-requests", new { question = text });
        var reason = await SendAsync(Officer, HttpMethod.Post, $"/claims/{id}/reject", new { reason = text });

        await AssertProblemAsync(question, HttpStatusCode.UnprocessableEntity, "question");
        await AssertProblemAsync(reason, HttpStatusCode.UnprocessableEntity, "reason");
    }

    [Theory]
    [MemberData(nameof(BadTexts))]
    public async Task A_bad_claimant_response_is_422(string text)
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        var requestId = await RequestInformationAsync(id);

        var response = await SendAsync(Claimant, HttpMethod.Post,
            $"/claims/{id}/information-requests/{requestId}/response", new { response = text });

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "response");
    }
}
