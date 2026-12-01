using ClaimTrack.Api.Messaging;
using ClaimTrack.Api.Persistence;
using ClaimTrack.Worker.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>
/// The real Api in memory, on a throw-away Postgres container (migrated and seeded by the Api's own
/// Development start-up). Needs Docker. With Colima, set before <c>dotnet test</c>:
///   DOCKER_HOST=unix://$HOME/.colima/default/docker.sock
///   TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/var/run/docker.sock
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:ClaimTrack", _postgres.GetConnectionString());

        // No Kafka here: the tests assert on the outbox rows, so the publisher that drains them is removed.
        builder.ConfigureTestServices(services => services.Remove(services.Single(s =>
            s.ServiceType == typeof(IHostedService) && s.ImplementationType == typeof(OutboxPublisher))));
    }

    /// <summary>Runs a query against the test database.</summary>
    public async Task<T> QueryAsync<T>(Func<ClaimTrackDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ClaimTrackDbContext>());
    }

    public string ConnectionString => _postgres.GetConnectionString();

    public NotificationsDbContext NotificationsDb() =>
        new(new DbContextOptionsBuilder<NotificationsDbContext>().UseNpgsql(ConnectionString).Options);

    async Task IAsyncLifetime.InitializeAsync()
    {
        await _postgres.StartAsync();

        // Fail loudly if the connection-string override ever stops working. Note what this does NOT cover: this
        // first query starts the Api, whose Development start-up has already migrated and seeded whatever
        // database it points at. The check stops the TESTS from writing to the wrong database, not the start-up.
        var actual = await QueryAsync(db => Task.FromResult(db.Database.GetConnectionString()));
        if (actual != _postgres.GetConnectionString())
            throw new InvalidOperationException("The Api is not using the test container's database.");

        // The Api reads the notifications table but the Worker owns it, so use the Worker's migrations.
        await using var notifications = NotificationsDb();
        await notifications.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

/// <summary>One Api and one database for all integration tests; tests in a collection run one at a time.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
