using System.Text.Json;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>The frontend is typed against /openapi/v1.json, so every claims endpoint must describe its answers.</summary>
public class OpenApiTests(ApiFixture api) : ApiTest(api)
{
    private const string Action = "200:ClaimDetail";

    [Theory]
    [InlineData("get", "/claims", "200:PagedResultOfClaimListItem", "400 401 422")]
    [InlineData("post", "/claims", "201:SubmitClaimResponse", "400 401 403 422")]
    [InlineData("get", "/claims/{id}", Action, "401 404")]
    [InlineData("post", "/claims/{id}/information-requests/{requestId}/response", Action, "400 401 403 404 409 422")]
    [InlineData("post", "/claims/{id}/assign", Action, "400 401 403 404 409 422")]
    [InlineData("put", "/claims/{id}/reserve", Action, "400 401 403 404 409 422")]
    [InlineData("post", "/claims/{id}/information-requests", Action, "400 401 403 404 409 422")]
    [InlineData("post", "/claims/{id}/approve", Action, "400 401 403 404 409 422")]
    [InlineData("post", "/claims/{id}/settle", Action, "400 401 403 404 409 422")]
    [InlineData("post", "/claims/{id}/reject", Action, "400 401 403 404 409 422")]
    public async Task A_claims_endpoint_publishes_its_responses(string method, string path, string success, string errors)
    {
        var document = JsonDocument.Parse(await Api.CreateClient().GetStringAsync("/openapi/v1.json")).RootElement;

        var responses = document.GetProperty("paths").GetProperty("/api/v1" + path).GetProperty(method).GetProperty("responses");

        var (status, schema) = (success.Split(':')[0], success.Split(':')[1]);
        var successSchema = responses.GetProperty(status).GetProperty("content").GetProperty("application/json")
            .GetProperty("schema").GetProperty("$ref").GetString();
        Assert.Equal($"#/components/schemas/{schema}", successSchema);
        // The success code and these errors, nothing else (e.g. submit must not also claim a 200).
        Assert.Equal(
            errors.Split(' ').Append(status).Order(),
            responses.EnumerateObject().Select(r => r.Name).Order());
    }
}
