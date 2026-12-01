using Microsoft.AspNetCore.Hosting;

namespace ClaimTrack.Api.Tests.Integration;

public class StartupTests(ApiFixture api) : ApiTest(api)
{
    /// <summary>The X-User-Id identity is a development stand-in, so no other environment may run it.</summary>
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void The_api_refuses_to_start_outside_Development(string environment)
    {
        using var factory = Api.WithWebHostBuilder(builder => builder.UseEnvironment(environment));

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("only runs with ASPNETCORE_ENVIRONMENT=Development", error.Message);
    }
}
