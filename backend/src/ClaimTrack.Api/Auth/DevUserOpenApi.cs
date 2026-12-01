using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace ClaimTrack.Api.Auth;

/// <summary>
/// Declares the development X-User-Id header in the OpenAPI document, so the Scalar UI (/scalar) can send it.
/// Paste one of the ids from GET /api/v1/users.
/// </summary>
public static class DevUserOpenApi
{
    private const string SchemeId = "DevUser";

    public static OpenApiOptions AddDevUserHeader(this OpenApiOptions options) =>
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[SchemeId] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = DevHeaderAuthenticationHandler.HeaderName,
                Description = "Development only: the id of a seeded user (see GET /api/v1/users).",
            };
            document.Security ??= [];
            document.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(SchemeId, document)] = [] });
            return Task.CompletedTask;
        });
}
