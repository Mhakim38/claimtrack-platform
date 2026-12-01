using ClaimTrack.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Errors;

/// <summary>
/// Turns domain and concurrency exceptions into RFC 7807 problem responses (error table in docs/api-contract.md).
/// Anything else falls through to the default 500 handler.
/// </summary>
public class ApiExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        ProblemDetails? problem = exception switch
        {
            InvalidTransitionException e => new ProblemDetails { Status = 409, Title = "Not allowed in the claim's current status", Detail = e.Message },
            NotAllowedException e => new ProblemDetails { Status = 403, Title = "Forbidden", Detail = e.Message },
            BusinessRuleException e => new HttpValidationProblemDetails(
                new Dictionary<string, string[]> { [e.Field] = [e.Message] })
            {
                Status = 422, Title = "Validation failed", Detail = e.Message,
            },
            // Someone else saved the claim between our read and our write (optimistic concurrency).
            DbUpdateConcurrencyException => new ProblemDetails
            {
                Status = 409, Title = "Concurrency conflict",
                Detail = "The claim was changed by someone else. Reload it and try again.",
            },
            // The request itself can't be read: malformed JSON, a wrong type ("amount":"abc"), a missing body,
            // an unparsable route/query value. Thrown by minimal API binding.
            BadHttpRequestException e => new ProblemDetails
            {
                Status = e.StatusCode, Title = "Bad request",
                Detail = "The request could not be read. Check the JSON body and parameter types.",
            },
            _ => null,
        };
        if (problem is null)
            return false;

        context.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
