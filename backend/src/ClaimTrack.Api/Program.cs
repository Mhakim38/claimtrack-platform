using ClaimTrack.Api.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---- Persistence -------------------------------------------------------------------------------
var connectionString = builder.Configuration.GetConnectionString("ClaimTrack")
    ?? throw new InvalidOperationException("Connection string 'ClaimTrack' is not configured.");
builder.Services.AddDbContext<ClaimTrackDbContext>(options => options
    .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", ClaimTrackDbContext.Schema))
    .UseSnakeCaseNamingConvention());

// ---- Messaging (outbox publisher) --------------------------------------------------------------
// The background publisher that sends outbox rows to Kafka is registered here (see Api/Messaging).

// ---- HTTP ---------------------------------------------------------------------------------------
builder.Services.AddOpenApi();

var app = builder.Build();

// ---- Development: migrate and seed --------------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ClaimTrackDbContext>();
    await db.Database.MigrateAsync();
    await DevSeeder.SeedAsync(db);
}

// ---- Pipeline -----------------------------------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.Run();
