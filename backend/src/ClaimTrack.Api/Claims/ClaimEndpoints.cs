using ClaimTrack.Api.Auth;
using ClaimTrack.Api.Persistence;
using ClaimTrack.Contracts;
using ClaimTrack.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Claims;

public static class ClaimEndpoints
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;
    private const int MaxPage = 10_000; // keeps (page - 1) * pageSize far from int overflow

    public static void MapClaimEndpoints(this RouteGroupBuilder api)
    {
        var claims = api.MapGroup("/claims").WithTags("Claims").RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // Shared
        claims.MapGet("/", ListClaims)
            .Produces<PagedResult<ClaimListItem>>()
            .ProducesProblem(StatusCodes.Status400BadRequest) // e.g. pageSize=abc
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
        claims.MapGet("/{id:guid}", GetClaim)
            .Produces<ClaimDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Claimant
        claims.MapPost("/", SubmitClaim).RequireAuthorization(Policies.Claimant)
            .Produces<SubmitClaimResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
        claims.MapPost("/{id:guid}/information-requests/{requestId:guid}/response", RespondToRequest)
            .RequireAuthorization(Policies.Claimant)
            .ProducesClaimAction();

        // Officer (the domain checks that the caller is an officer, and the assigned one where needed)
        var staff = claims.MapGroup("/").RequireAuthorization(Policies.Staff);
        staff.MapPost("/{id:guid}/assign", (Guid id, HttpContext http, ClaimTrackDbContext db, TimeProvider clock) =>
            ActAsync(id, http, db, (claim, me) => claim.Assign(me, clock.GetUtcNow())))
            .ProducesClaimAction();
        staff.MapPut("/{id:guid}/reserve", async (Guid id, AmountRequest body, HttpContext http, ClaimTrackDbContext db, TimeProvider clock) =>
            Required(body.Amount, "amount")
            ?? await ActAsync(id, http, db, (claim, me) => claim.SetReserve(me, body.Amount!.Value, clock.GetUtcNow())))
            .ProducesClaimAction();
        staff.MapPost("/{id:guid}/information-requests", (Guid id, QuestionRequest body, HttpContext http, ClaimTrackDbContext db, TimeProvider clock) =>
            ActAsync(id, http, db, (claim, me) => claim.RequestInformation(me, body.Question ?? "", clock.GetUtcNow())))
            .ProducesClaimAction();
        staff.MapPost("/{id:guid}/approve", ApproveClaim).ProducesClaimAction();
        staff.MapPost("/{id:guid}/settle", (Guid id, HttpContext http, ClaimTrackDbContext db, TimeProvider clock) =>
            ActAsync(id, http, db, (claim, me) => claim.Settle(me, clock.GetUtcNow())))
            .ProducesClaimAction();
        staff.MapPost("/{id:guid}/reject", (Guid id, ReasonRequest body, HttpContext http, ClaimTrackDbContext db, TimeProvider clock) =>
            ActAsync(id, http, db, (claim, me) => claim.Reject(me, body.Reason ?? "", clock.GetUtcNow())))
            .ProducesClaimAction();
    }

    /// <summary>What every state-changing claim endpoint can answer, for the OpenAPI document.</summary>
    private static RouteHandlerBuilder ProducesClaimAction(this RouteHandlerBuilder builder) => builder
        .Produces<ClaimDetail>()
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

    // ---- Reads -----------------------------------------------------------------------------------

    /// <summary>
    /// Claimants get their own claims; staff get the work queue with filters. Newest first, paged.
    /// </summary>
    private static async Task<IResult> ListClaims(
        HttpContext http, ClaimTrackDbContext db,
        string? status, string? assigned, string? market, string? type, int? page, int? pageSize)
    {
        var ct = http.RequestAborted;
        var me = await db.CurrentUserAsync(http.User, ct);
        var errors = new Dictionary<string, string[]>();
        var query = db.Claims.AsNoTracking().VisibleTo(me);

        if (status is not null)
        {
            if (TryParseName<ClaimStatus>(status, out var s)) query = query.Where(c => c.Status == s);
            else errors["status"] = [$"Unknown status '{status}'."];
        }
        if (market is not null)
        {
            if (TryParseName<Market>(market, out var m)) query = query.Where(c => c.Market == m);
            else errors["market"] = [$"Unknown market '{market}'."];
        }
        if (type is not null)
        {
            if (TryParseName<ClaimType>(type, out var t)) query = query.Where(c => c.Type == t);
            else errors["type"] = [$"Unknown type '{type}'."];
        }
        // The assignment filter is for the staff queue; a claimant's list ignores it.
        switch (me.Role == Role.Claimant ? null : assigned?.ToLowerInvariant())
        {
            case null or "any": break;
            case "me": query = query.Where(c => c.AssignedOfficerId == me.Id); break;
            case "unassigned": query = query.Where(c => c.AssignedOfficerId == null); break;
            default: errors["assigned"] = ["Use me, unassigned or any."]; break;
        }
        var size = pageSize ?? DefaultPageSize;
        var number = page ?? 1;
        if (size is < 1 or > MaxPageSize) errors["pageSize"] = [$"Must be between 1 and {MaxPageSize}."];
        if (number is < 1 or > MaxPage) errors["page"] = [$"Must be between 1 and {MaxPage}."];
        if (errors.Count > 0)
            return Results.ValidationProblem(errors, statusCode: StatusCodes.Status422UnprocessableEntity);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(c => c.SubmittedAt)
            .Skip((number - 1) * size)
            .Take(size)
            .Select(c => new ClaimListItem(
                c.Id, c.ClaimNumber, c.Status, c.Type, c.Market, c.Currency, c.IncidentDate, c.EstimatedLoss, c.SubmittedAt,
                db.Users.Where(u => u.Id == c.ClaimantId).Select(u => u.Name).First(),
                db.Users.Where(u => u.Id == c.AssignedOfficerId).Select(u => u.Name).FirstOrDefault()))
            .ToListAsync(ct);

        return Results.Ok(new PagedResult<ClaimListItem>(items, number, size, total));
    }

    private static async Task<IResult> GetClaim(Guid id, HttpContext http, ClaimTrackDbContext db)
    {
        var ct = http.RequestAborted;
        var me = await db.CurrentUserAsync(http.User, ct);
        var claim = await LoadAsync(db, id, me, ct);
        return claim is null ? ClaimNotFound() : await DetailResultAsync(db, claim, me, http);
    }

    // ---- Claimant writes ---------------------------------------------------------------------------

    private static async Task<IResult> SubmitClaim(SubmitClaimRequest body, HttpContext http, ClaimTrackDbContext db, TimeProvider clock)
    {
        var ct = http.RequestAborted;
        var errors = new Dictionary<string, string[]>();
        if (body.PolicyId is null) errors["policyId"] = ["Policy is required."];
        if (body.IncidentDate is null) errors["incidentDate"] = ["Incident date is required."];
        if (body.EstimatedLoss is null) errors["estimatedLoss"] = ["Estimated loss is required."];
        if (errors.Count > 0)
            return Results.ValidationProblem(errors, statusCode: StatusCodes.Status422UnprocessableEntity);

        var me = await db.CurrentUserAsync(http.User, ct);
        // Only the caller's own policies; someone else's policy id looks exactly like an unknown one.
        var policy = await db.Policies.AsNoTracking().FirstOrDefaultAsync(p => p.Id == body.PolicyId && p.HolderId == me.Id, ct);
        if (policy is null)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["policyId"] = ["Unknown policy."] },
                statusCode: StatusCodes.Status422UnprocessableEntity);

        var now = clock.GetUtcNow();
        var claimNumber = await ClaimNumbers.NextAsync(db, policy.Market, now, ct);
        var claim = Claim.Submit(me, policy, claimNumber, body.IncidentDate!.Value, body.IncidentLocation ?? "",
            body.Description ?? "", body.EstimatedLoss!.Value, now);
        db.Claims.Add(claim);
        await db.SaveChangesAsync(ct);

        return Results.Created($"/api/v1/claims/{claim.Id}", new SubmitClaimResponse(claim.Id, claim.ClaimNumber, claim.Status));
    }

    private static async Task<IResult> RespondToRequest(
        Guid id, Guid requestId, ResponseRequest body, HttpContext http, ClaimTrackDbContext db, TimeProvider clock) =>
        await ActAsync(id, http, db, (claim, me) => claim.ProvideInformation(me, requestId, body.Response ?? "", clock.GetUtcNow()),
            requestId);

    // ---- Officer writes ----------------------------------------------------------------------------

    private static async Task<IResult> ApproveClaim(Guid id, AmountRequest body, HttpContext http, ClaimTrackDbContext db, TimeProvider clock) =>
        Required(body.Amount, "amount")
        ?? await ActAsync(id, http, db, (claim, me) => claim.Approve(me, body.Amount!.Value, clock.GetUtcNow()));

    // ---- Shared plumbing ---------------------------------------------------------------------------

    /// <summary>
    /// Every state change: load the claim the caller can see (404 otherwise), honour If-Match (409 if stale),
    /// run the domain action (which throws for 403/409/422), save claim + audit + outbox in one transaction,
    /// and return the fresh detail with its new ETag.
    /// </summary>
    private static async Task<IResult> ActAsync(
        Guid id, HttpContext http, ClaimTrackDbContext db, Action<Claim, User> action, Guid? requestId = null)
    {
        var ct = http.RequestAborted;
        var me = await db.CurrentUserAsync(http.User, ct);
        var claim = await LoadAsync(db, id, me, ct, tracked: true);
        if (claim is null)
            return ClaimNotFound();
        if (requestId is not null && claim.InformationRequests.All(r => r.Id != requestId))
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Information request not found");
        if (IsStale(http.Request, claim))
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Concurrency conflict",
                detail: $"The claim is now at version {claim.Version}. Reload it and try again.");

        action(claim, me);
        await db.SaveChangesAsync(ct); // a concurrent save in between → DbUpdateConcurrencyException → 409

        return await DetailResultAsync(db, claim, me, http);
    }

    private static Task<Claim?> LoadAsync(ClaimTrackDbContext db, Guid id, User me, CancellationToken ct, bool tracked = false)
    {
        var query = db.Claims.VisibleTo(me).Include(c => c.History).Include(c => c.InformationRequests).AsSplitQuery();
        if (!tracked) query = query.AsNoTracking();
        return query.FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    /// <summary>If-Match is optional. When sent (as <c>3</c> or <c>"3"</c>) it must equal the current version.</summary>
    private static bool IsStale(HttpRequest request, Claim claim)
    {
        var ifMatch = request.Headers.IfMatch.ToString();
        if (string.IsNullOrWhiteSpace(ifMatch))
            return false;
        return !int.TryParse(ifMatch.Trim().Trim('"'), out var version) || version != claim.Version;
    }

    private static async Task<IResult> DetailResultAsync(ClaimTrackDbContext db, Claim claim, User viewer, HttpContext http)
    {
        var ct = http.RequestAborted;
        var policy = await db.Policies.AsNoTracking().SingleAsync(p => p.Id == claim.PolicyId, ct);
        var userIds = claim.History.Select(h => h.ActorId).Append(claim.ClaimantId).ToList();
        if (claim.AssignedOfficerId is { } officerId) userIds.Add(officerId);
        var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);

        // The reserve is the insurer's internal estimate: claimants don't see it (see docs/domain.md).
        var isClaimant = viewer.Role == Role.Claimant;
        var history = claim.History
            .Where(h => !(isClaimant && h.Type == ClaimEventTypes.ReserveSet))
            .OrderBy(h => h.OccurredAt)
            .Select(h => new HistoryEntryDto(h.Type, h.OccurredAt, h.Detail, names.GetValueOrDefault(h.ActorId, "Unknown")))
            .ToList();
        var requests = claim.InformationRequests
            .OrderBy(r => r.AskedAt)
            .Select(r => new InformationRequestDto(r.Id, r.Question, r.AskedAt, r.Response, r.RespondedAt, r.Status))
            .ToList();

        var detail = new ClaimDetail(
            claim.Id, claim.ClaimNumber, claim.Status, claim.Type, claim.Market, claim.Currency,
            claim.IncidentDate, claim.IncidentLocation, claim.Description,
            claim.EstimatedLoss, isClaimant ? null : claim.ReserveAmount, claim.ApprovedAmount, claim.SettledAmount, claim.RejectionReason,
            claim.SubmittedAt, claim.UpdatedAt, claim.Version,
            policy.Id, policy.PolicyNumber, policy.Product, claim.SumInsured,
            claim.ClaimantId, names[claim.ClaimantId],
            claim.AssignedOfficerId, claim.AssignedOfficerId is { } id ? names.GetValueOrDefault(id) : null,
            requests, history);

        http.Response.Headers.ETag = $"\"{claim.Version}\"";
        return Results.Ok(detail);
    }

    /// <summary>
    /// One enum value by name (case-insensitive). Enum.TryParse alone would also accept numbers like "99"
    /// and comma lists like "Submitted,UnderReview", which it silently combines into one value.
    /// </summary>
    internal static bool TryParseName<TEnum>(string value, out TEnum result) where TEnum : struct, Enum
    {
        result = default;
        if (value.Contains(',') || int.TryParse(value, out _))
            return false;
        return Enum.TryParse(value, true, out result) && Enum.IsDefined(result);
    }

    private static IResult? Required<T>(T? value, string field) where T : struct =>
        value is null
            ? Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [$"{field} is required."] },
                statusCode: StatusCodes.Status422UnprocessableEntity)
            : null;

    private static IResult ClaimNotFound() =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Claim not found");
}
