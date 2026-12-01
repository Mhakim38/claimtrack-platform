using System.Text.Json.Serialization;
using ClaimTrack.Api.Auth;
using ClaimTrack.Api.Claims;
using ClaimTrack.Api.Dashboard;
using ClaimTrack.Api.Errors;
using ClaimTrack.Api.Messaging;
using ClaimTrack.Api.Notifications;
using ClaimTrack.Api.Persistence;
using ClaimTrack.Api.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
const string FrontendCors = "Frontend";

// ---- Persistence -------------------------------------------------------------------------------
var connectionString = builder.Configuration.GetConnectionString("ClaimTrack")
    ?? throw new InvalidOperationException("Connection string 'ClaimTrack' is not configured.");
builder.Services.AddDbContext<ClaimTrackDbContext>(options => options
    .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", ClaimTrackDbContext.Schema))
    .UseSnakeCaseNamingConvention());

// ---- Messaging (outbox publisher) --------------------------------------------------------------
// Background service: sends unsent claims.outbox_messages rows to Kafka (see Api/Messaging, docs/events.md).
builder.Services.AddOutboxPublisher<ClaimTrackDbContext>(builder.Configuration);

// ---- Notifications (read side of the Worker's schema) ------------------------------------------
builder.Services.AddClaimantNotifications(builder.Configuration);

// ---- Identity (development header, see docs/scope.md) ------------------------------------------
builder.Services
    .AddAuthentication(DevHeaderAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, DevHeaderAuthenticationHandler>(DevHeaderAuthenticationHandler.SchemeName, null);
builder.Services.AddAuthorizationBuilder().AddClaimTrackPolicies();

// ---- HTTP ---------------------------------------------------------------------------------------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(o => o.AddPolicy(FrontendCors, p => p
    .WithOrigins("http://localhost:4200")
    .AllowAnyMethod()
    .WithHeaders("Content-Type", DevHeaderAuthenticationHandler.HeaderName, "If-Match")
    .WithExposedHeaders("ETag", "Location")));
builder.Services.AddOpenApi(o => o.AddDevUserHeader());

var app = builder.Build();

// The X-User-Id identity is a development stand-in (docs/scope.md), so refuse to run anywhere else.
if (!app.Environment.IsDevelopment())
    throw new InvalidOperationException(
        "ClaimTrack.Api uses the development X-User-Id identity and only runs with ASPNETCORE_ENVIRONMENT=Development. " +
        "Replace it with real authentication (e.g. JWT bearer) before running in any other environment.");

// ---- Development: migrate and seed --------------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ClaimTrackDbContext>();
    await db.Database.MigrateAsync();
    await DevSeeder.SeedAsync(db);
}

// ---- Pipeline -----------------------------------------------------------------------------------
app.UseExceptionHandler();
app.UseStatusCodePages(); // empty 401/403/404 responses get a problem+json body
app.UseCors(FrontendCors);
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
    app.MapScalarApiReference(); // API reference UI at /scalar
}

var api = app.MapGroup("/api/v1");
api.MapUserEndpoints();
api.MapClaimEndpoints();
api.MapDashboardEndpoints();
app.MapNotificationEndpoints();

app.Run();
