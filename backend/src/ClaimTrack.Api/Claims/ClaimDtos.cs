using ClaimTrack.Domain;

namespace ClaimTrack.Api.Claims;

// ---- Requests ------------------------------------------------------------------------------------
// Fields are nullable so a missing field becomes a clear 422 from us, not a vague 400 from the JSON binder.

public sealed record SubmitClaimRequest(
    Guid? PolicyId, DateOnly? IncidentDate, string? IncidentLocation, string? Description, decimal? EstimatedLoss);

public sealed record AmountRequest(decimal? Amount);
public sealed record QuestionRequest(string? Question);
public sealed record ResponseRequest(string? Response);
public sealed record ReasonRequest(string? Reason);

// ---- Responses -----------------------------------------------------------------------------------

public sealed record SubmitClaimResponse(Guid Id, string ClaimNumber, ClaimStatus Status);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record ClaimListItem(
    Guid Id, string ClaimNumber, ClaimStatus Status, ClaimType Type, Market Market, string Currency,
    DateOnly IncidentDate, decimal EstimatedLoss, DateTimeOffset SubmittedAt,
    string ClaimantName, string? AssignedOfficerName);

/// <summary>
/// Claim detail. For claimant callers <c>ReserveAmount</c> is null and ReserveSet history is left out:
/// the reserve is the insurer's internal estimate (see docs/domain.md).
/// </summary>
public sealed record ClaimDetail(
    Guid Id, string ClaimNumber, ClaimStatus Status, ClaimType Type, Market Market, string Currency,
    DateOnly IncidentDate, string IncidentLocation, string Description,
    decimal EstimatedLoss, decimal? ReserveAmount, decimal? ApprovedAmount, decimal? SettledAmount, string? RejectionReason,
    DateTimeOffset SubmittedAt, DateTimeOffset UpdatedAt, int Version,
    Guid PolicyId, string PolicyNumber, ClaimType Product, decimal SumInsured,
    Guid ClaimantId, string ClaimantName, Guid? AssignedOfficerId, string? AssignedOfficerName,
    IReadOnlyList<InformationRequestDto> InformationRequests,
    IReadOnlyList<HistoryEntryDto> History);

public sealed record InformationRequestDto(
    Guid Id, string Question, DateTimeOffset AskedAt, string? Response, DateTimeOffset? RespondedAt, InformationRequestStatus Status);

/// <summary><c>Type</c> is one of the ClaimEventTypes strings, e.g. "ClaimApproved".</summary>
public sealed record HistoryEntryDto(string Type, DateTimeOffset OccurredAt, string Detail, string ActorName);
