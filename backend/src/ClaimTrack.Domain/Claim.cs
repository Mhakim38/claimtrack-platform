using ClaimTrack.Contracts;

namespace ClaimTrack.Domain;

/// <summary>
/// The aggregate root. Every state change goes through a method here, which checks the rules from
/// docs/domain.md, bumps <see cref="Version"/>, appends an audit <see cref="ClaimEvent"/> and queues a
/// <see cref="ClaimDomainEvent"/> for the outbox.
/// Check order in every action: role (403) → status (409) → assigned officer (403) → input values (422).
/// </summary>
public class Claim
{
    public const int MaxTextLength = 2000;

    /// <summary>Largest amount accepted; well inside the numeric(18,2) column, so no overflow reaches the database.</summary>
    public const decimal MaxAmount = 999_999_999_999.99m;

    private readonly List<ClaimEvent> _history = [];
    private readonly List<InformationRequest> _informationRequests = [];
    private readonly List<ClaimDomainEvent> _pendingEvents = [];

    public Guid Id { get; private set; }
    public string ClaimNumber { get; private set; } = "";
    public Guid PolicyId { get; private set; }
    public Guid ClaimantId { get; private set; }
    public Guid? AssignedOfficerId { get; private set; }
    public ClaimType Type { get; private set; }
    public Market Market { get; private set; }
    public string Currency { get; private set; } = "";
    public DateOnly IncidentDate { get; private set; }
    public string IncidentLocation { get; private set; } = "";
    public string Description { get; private set; } = "";
    /// <summary>The policy's sum insured when the claim was submitted: the cap for reserve and approval.</summary>
    public decimal SumInsured { get; private set; }
    public decimal EstimatedLoss { get; private set; }
    public decimal ReserveAmount { get; private set; }
    public decimal? ApprovedAmount { get; private set; }
    public decimal? SettledAmount { get; private set; }
    public string? RejectionReason { get; private set; }
    public ClaimStatus Status { get; private set; }
    public DateTimeOffset SubmittedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Concurrency token: +1 on every change. Also the event <c>sequence</c>.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<ClaimEvent> History => _history;
    public IReadOnlyList<InformationRequest> InformationRequests => _informationRequests;

    /// <summary>Events raised since the claim was loaded. Not persisted on the claim itself.</summary>
    public IReadOnlyList<ClaimDomainEvent> PendingEvents => _pendingEvents;

    public bool IsOpen => Status is not (ClaimStatus.Settled or ClaimStatus.Rejected);

    public InformationRequest? OpenInformationRequest =>
        _informationRequests.FirstOrDefault(r => r.Status == InformationRequestStatus.Open);

    private Claim() { } // EF

    public static Claim Submit(
        User claimant, Policy policy, string claimNumber, DateOnly incidentDate, string incidentLocation,
        string description, decimal estimatedLoss, DateTimeOffset now)
    {
        if (claimant.Role != Role.Claimant)
            throw new NotAllowedException("Only claimants can submit claims.");
        if (policy.HolderId != claimant.Id)
            throw new BusinessRuleException("policyId", "The policy does not belong to this claimant.");
        if (estimatedLoss <= 0)
            throw new BusinessRuleException("estimatedLoss", "Estimated loss must be greater than zero.");
        RequireMoney(estimatedLoss, "estimatedLoss", "Estimated loss");
        // incidentDate is the claimant's LOCAL date, but we only know UTC. In UTC+7/+8 markets "today" can
        // already be tomorrow in UTC terms, so allow up to UTC today + 1 day.
        if (incidentDate > DateOnly.FromDateTime(now.UtcDateTime).AddDays(1))
            throw new BusinessRuleException("incidentDate", "Incident date cannot be in the future.");
        if (!policy.Covers(incidentDate))
            throw new BusinessRuleException("incidentDate",
                $"The incident date is outside the policy's cover period ({policy.InceptionDate:yyyy-MM-dd} to {policy.ExpiryDate:yyyy-MM-dd}).");
        RequireText(incidentLocation, "incidentLocation", "Incident location");
        RequireText(description, "description", "Description");

        var claim = new Claim
        {
            Id = Guid.NewGuid(),
            ClaimNumber = claimNumber,
            PolicyId = policy.Id,
            ClaimantId = claimant.Id,
            Type = policy.Product, // a claim's type is always its policy's product
            // Copied from the policy so the claim keeps them even if the policy changes later.
            Market = policy.Market,
            Currency = policy.Currency,
            SumInsured = policy.SumInsured,
            IncidentDate = incidentDate,
            IncidentLocation = incidentLocation.Trim(),
            Description = description.Trim(),
            EstimatedLoss = estimatedLoss,
            // Until an officer sets one: the estimate, but never more than the policy can pay.
            ReserveAmount = Math.Min(estimatedLoss, policy.SumInsured),
            Status = ClaimStatus.Submitted,
            SubmittedAt = now,
        };
        claim.Record(ClaimEventTypes.ClaimSubmitted, claimant, now, $"Claim submitted, estimated loss {Money(estimatedLoss)} {claim.Currency}",
            new ClaimSubmittedData(claim.Market.ToString(), claim.Type.ToString(), claim.Currency, estimatedLoss));
        return claim;
    }

    public void Assign(User officer, DateTimeOffset now)
    {
        RequireStaffActor(officer);
        if (Status != ClaimStatus.Submitted)
            throw new InvalidTransitionException(Status is ClaimStatus.UnderReview or ClaimStatus.AwaitingInformation
                ? "This claim has already been assigned to an officer."
                : $"A claim in status {Status} cannot be assigned.");

        AssignedOfficerId = officer.Id;
        Status = ClaimStatus.UnderReview;
        Record(ClaimEventTypes.ClaimAssigned, officer, now, $"Assigned to {officer.Name}", new ClaimAssignedData(officer.Id));
    }

    public void SetReserve(User officer, decimal amount, DateTimeOffset now)
    {
        RequireStaffActor(officer);
        // Reserves get revised as information arrives, so this is also allowed while waiting for the claimant.
        RequireStatus("set a reserve on", ClaimStatus.UnderReview, ClaimStatus.AwaitingInformation);
        RequireAssignedOfficer(officer);
        if (amount < 0)
            throw new BusinessRuleException("amount", "Reserve cannot be negative.");
        RequireMoney(amount, "amount", "Reserve");
        if (amount > SumInsured)
            throw new BusinessRuleException("amount", $"Reserve cannot exceed the sum insured ({Money(SumInsured)} {Currency}).");

        ReserveAmount = amount;
        Record(ClaimEventTypes.ReserveSet, officer, now, $"Reserve set to {Money(amount)} {Currency}", new ReserveSetData(amount, Currency));
    }

    public InformationRequest RequestInformation(User officer, string question, DateTimeOffset now)
    {
        RequireStaffActor(officer);
        RequireStatus("request information on", ClaimStatus.UnderReview);
        RequireAssignedOfficer(officer);
        // Can't happen while UnderReview (answering is what moves it back), but the rule is explicit in the domain.
        if (OpenInformationRequest is not null)
            throw new InvalidTransitionException("There is already an open information request.");
        RequireText(question, "question", "Question");

        var request = new InformationRequest(Guid.NewGuid(), Id, question.Trim(), officer.Id, now);
        _informationRequests.Add(request);
        Status = ClaimStatus.AwaitingInformation;
        Record(ClaimEventTypes.InformationRequested, officer, now, $"Information requested: {request.Question}",
            new InformationRequestedData(request.Id, request.Question));
        return request;
    }

    public void ProvideInformation(User claimant, Guid requestId, string response, DateTimeOffset now)
    {
        RequireRole(claimant, Role.Claimant);
        if (claimant.Id != ClaimantId)
            throw new NotAllowedException("Only the claimant who owns this claim can respond.");
        RequireStatus("respond to", ClaimStatus.AwaitingInformation);
        var request = OpenInformationRequest;
        if (request is null || request.Id != requestId)
            throw new InvalidTransitionException("That information request is not open.");
        RequireText(response, "response", "Response");

        request.Answer(response.Trim(), now);
        Status = ClaimStatus.UnderReview;
        Record(ClaimEventTypes.InformationProvided, claimant, now, "Claimant responded to the information request",
            new InformationProvidedData(request.Id));
    }

    public void Approve(User officer, decimal amount, DateTimeOffset now)
    {
        RequireStaffActor(officer);
        RequireStatus("approve", ClaimStatus.UnderReview);
        RequireAssignedOfficer(officer);
        if (amount <= 0)
            throw new BusinessRuleException("amount", "Approved amount must be greater than zero.");
        RequireMoney(amount, "amount", "Approved amount");
        if (amount > SumInsured)
            throw new BusinessRuleException("amount", $"Approved amount cannot exceed the sum insured ({Money(SumInsured)} {Currency}).");

        ApprovedAmount = amount;
        Status = ClaimStatus.Approved;
        Record(ClaimEventTypes.ClaimApproved, officer, now, $"Approved for {Money(amount)} {Currency}", new ClaimApprovedData(amount, Currency));
    }

    public void Settle(User officer, DateTimeOffset now)
    {
        RequireStaffActor(officer);
        RequireStatus("settle", ClaimStatus.Approved);
        RequireAssignedOfficer(officer);

        // Settlement records the decision only; the payment itself is out of scope.
        SettledAmount = ApprovedAmount;
        Status = ClaimStatus.Settled;
        Record(ClaimEventTypes.ClaimSettled, officer, now, $"Settled for {Money(SettledAmount!.Value)} {Currency}",
            new ClaimSettledData(SettledAmount!.Value, Currency));
    }

    public void Reject(User officer, string reason, DateTimeOffset now)
    {
        RequireStaffActor(officer);
        RequireStatus("reject", ClaimStatus.Submitted, ClaimStatus.UnderReview, ClaimStatus.AwaitingInformation);
        // Any officer may reject an unassigned (Submitted) claim; after that only the assigned officer.
        if (Status != ClaimStatus.Submitted)
            RequireAssignedOfficer(officer);
        RequireText(reason, "reason", "Reason");

        // Rejecting an unassigned claim makes the rejecting officer its owner, so workload counts it.
        AssignedOfficerId ??= officer.Id;
        RejectionReason = reason.Trim();
        Status = ClaimStatus.Rejected;
        Record(ClaimEventTypes.ClaimRejected, officer, now, $"Rejected: {RejectionReason}", new ClaimRejectedData(RejectionReason));
    }

    /// <summary>
    /// What the insurer may still have to pay on this claim (docs/domain.md, "Liability exposure").
    /// Never more than the sum insured: the estimate is the claimant's view, exposure is the maximum payable.
    /// </summary>
    public decimal OutstandingLiability() => Status switch
    {
        ClaimStatus.Submitted => Math.Min(EstimatedLoss, SumInsured),
        ClaimStatus.UnderReview or ClaimStatus.AwaitingInformation => ReserveAmount,
        ClaimStatus.Approved => ApprovedAmount ?? 0,
        _ => 0,
    };

    /// <summary>Called by persistence once the events are safely in the outbox.</summary>
    public void ClearPendingEvents() => _pendingEvents.Clear();

    private void Record(string eventType, User actor, DateTimeOffset now, string detail, object data)
    {
        Version++;
        UpdatedAt = now;
        _history.Add(new ClaimEvent(Guid.NewGuid(), Id, eventType, actor.Id, now, detail));
        _pendingEvents.Add(new ClaimDomainEvent(Guid.NewGuid(), eventType, now, Version, data));
    }

    /// <summary>
    /// The single place that decides which role may work claims. Managers are view-only for now
    /// (product decision Q-hana-2). Allowing them is a change to this line only.
    /// </summary>
    public static bool CanActOnClaims(Role role) => role == Role.Officer;

    private static void RequireStaffActor(User user)
    {
        if (!CanActOnClaims(user.Role))
            throw new NotAllowedException("Only claims officers can do this.");
    }

    private static void RequireRole(User user, Role role)
    {
        if (user.Role != role)
            throw new NotAllowedException($"Only a user with role {role} can do this.");
    }

    private void RequireStatus(string action, params ClaimStatus[] allowed)
    {
        if (!allowed.Contains(Status))
            throw new InvalidTransitionException($"Cannot {action} a claim in status {Status}.");
    }

    private void RequireAssignedOfficer(User officer)
    {
        if (AssignedOfficerId != officer.Id)
            throw new NotAllowedException("Only the officer assigned to this claim can do this.");
    }

    /// <summary>Amounts in audit text: thousands separators, always 2 decimals, culture-independent.</summary>
    private static string Money(decimal amount) => amount.ToString("#,0.00", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Every amount is stored with 2 decimals (all currencies, IDR included). Anything finer is refused rather than
    /// rounded, so the response, the stored claim, the audit text and the Kafka event always show the same number.
    /// </summary>
    private static void RequireMoney(decimal amount, string field, string label)
    {
        if (decimal.Round(amount, 2) != amount)
            throw new BusinessRuleException(field, $"{label} can have at most 2 decimal places.");
        if (amount > MaxAmount)
            throw new BusinessRuleException(field, $"{label} cannot be more than {Money(MaxAmount)}.");
    }

    private static void RequireText(string? value, string field, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new BusinessRuleException(field, $"{label} is required.");
        if (value.Length > MaxTextLength)
            throw new BusinessRuleException(field, $"{label} must be at most {MaxTextLength} characters.");
        // Postgres text can't hold NUL characters; refuse them here instead of failing at save time.
        if (value.Contains('\0'))
            throw new BusinessRuleException(field, $"{label} contains an invalid character.");
    }
}
