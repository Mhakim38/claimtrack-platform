using ClaimTrack.Worker.Data;
using ClaimTrack.Worker.Messaging;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("ClaimTrack")
    ?? throw new InvalidOperationException("Connection string 'ClaimTrack' is not configured.");

builder.Services.AddDbContext<NotificationsDbContext>(options => options.UseNpgsql(
    connectionString,
    npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", NotificationsDbContext.Schema)));
builder.Services.AddScoped<ClaimEventHandler>();
builder.Services.AddHostedService<ClaimEventsConsumer>();

var host = builder.Build();

// Local-run convenience: create or update the notifications schema before consuming.
using (var scope = host.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync();
}

await host.RunAsync();
