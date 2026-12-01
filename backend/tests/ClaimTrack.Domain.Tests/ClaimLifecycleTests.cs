using ClaimTrack.Contracts;
using static ClaimTrack.Domain.Tests.ClaimFixture;

namespace ClaimTrack.Domain.Tests;

/// <summary>Every allowed transition in docs/domain.md, and what each one records.</summary>
public class ClaimLifecycleTests
{
    [Fact]
    public void Submit_creates_a_submitted_claim_copying_market_and_currency_from_the_policy()
    {
        var claim = Submitted();

        Assert.Equal(ClaimStatus.Submitted, claim.Status);
        Assert.Equal(Market.MY, claim.Market);
        Assert.Equal("MYR", claim.Currency);
        Assert.Equal(ClaimType.Motor, claim.Type);
        Assert.Equal(Claimant.Id, claim.ClaimantId);
        Assert.Equal(EstimatedLoss, claim.ReserveAmount); // reserve starts at the estimate
        Assert.Null(claim.AssignedOfficerId);
        Assert.Equal(1, claim.Version);
        AssertLastEvent(claim, ClaimEventTypes.ClaimSubmitted, Claimant);
        Assert.Equal(new ClaimSubmittedData("MY", "Motor", "MYR", EstimatedLoss), claim.PendingEvents[^1].Data);
    }

    [Fact]
    public void Assign_moves_to_under_review_and_assigns_the_officer()
    {
        var claim = Submitted();

        claim.Assign(Officer, Now);

        Assert.Equal(ClaimStatus.UnderReview, claim.Status);
        Assert.Equal(Officer.Id, claim.AssignedOfficerId);
        AssertLastEvent(claim, ClaimEventTypes.ClaimAssigned, Officer);
        Assert.Equal(new ClaimAssignedData(Officer.Id), claim.PendingEvents[^1].Data);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12_345.67)]
    public void SetReserve_updates_the_reserve_and_keeps_the_status(decimal amount)
    {
        var claim = UnderReview();

        claim.SetReserve(Officer, amount, Now);

        Assert.Equal(ClaimStatus.UnderReview, claim.Status);
        Assert.Equal(amount, claim.ReserveAmount);
        AssertLastEvent(claim, ClaimEventTypes.ReserveSet, Officer);
        Assert.Equal(new ReserveSetData(amount, "MYR"), claim.PendingEvents[^1].Data);
    }

    [Fact]
    public void SetReserve_is_allowed_while_awaiting_information_and_keeps_waiting()
    {
        var claim = AwaitingInformation();

        claim.SetReserve(Officer, 9_000m, Now);

        Assert.Equal(ClaimStatus.AwaitingInformation, claim.Status);
        Assert.Equal(9_000m, claim.ReserveAmount);
        Assert.NotNull(claim.OpenInformationRequest);
    }

    [Fact]
    public void Claim_type_is_the_policy_product()
    {
        var property = new Policy(Guid.NewGuid(), "POL-MY-P-1", Claimant.Id, ClaimType.Property, Market.MY, 100_000m,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        var claim = Claim.Submit(Claimant, property, "CLM-MY-2026-000009", new DateOnly(2026, 11, 1), "Ipoh", "Flood.", 500m, Now);

        Assert.Equal(ClaimType.Property, claim.Type);
    }

    [Fact]
    public void RequestInformation_opens_a_request_and_waits_for_the_claimant()
    {
        var claim = UnderReview();

        var request = claim.RequestInformation(Officer, "  Police report number?  ", Now);

        Assert.Equal(ClaimStatus.AwaitingInformation, claim.Status);
        Assert.Equal("Police report number?", request.Question);
        Assert.Equal(InformationRequestStatus.Open, request.Status);
        Assert.Same(request, claim.OpenInformationRequest);
        AssertLastEvent(claim, ClaimEventTypes.InformationRequested, Officer);
        Assert.Equal(new InformationRequestedData(request.Id, "Police report number?"), claim.PendingEvents[^1].Data);
    }

    [Fact]
    public void ProvideInformation_answers_the_open_request_and_returns_to_review()
    {
        var claim = AwaitingInformation();
        var request = claim.OpenInformationRequest!;

        claim.ProvideInformation(Claimant, request.Id, "PR-12345", Now);

        Assert.Equal(ClaimStatus.UnderReview, claim.Status);
        Assert.Equal(InformationRequestStatus.Answered, request.Status);
        Assert.Equal("PR-12345", request.Response);
        Assert.Null(claim.OpenInformationRequest);
        AssertLastEvent(claim, ClaimEventTypes.InformationProvided, Claimant);
        Assert.Equal(new InformationProvidedData(request.Id), claim.PendingEvents[^1].Data);
    }

    [Fact]
    public void A_new_request_can_be_opened_after_the_previous_one_was_answered()
    {
        var claim = AwaitingInformation();
        claim.ProvideInformation(Claimant, claim.OpenInformationRequest!.Id, "Answer", Now);

        claim.RequestInformation(Officer, "One more thing?", Now);

        Assert.Equal(2, claim.InformationRequests.Count);
        Assert.Equal(ClaimStatus.AwaitingInformation, claim.Status);
    }

    [Fact]
    public void Approve_records_the_amount()
    {
        var claim = UnderReview();

        claim.Approve(Officer, 7_000m, MotorPolicy, Now);

        Assert.Equal(ClaimStatus.Approved, claim.Status);
        Assert.Equal(7_000m, claim.ApprovedAmount);
        AssertLastEvent(claim, ClaimEventTypes.ClaimApproved, Officer);
        Assert.Equal(new ClaimApprovedData(7_000m, "MYR"), claim.PendingEvents[^1].Data);
    }

    [Fact]
    public void Approve_allows_exactly_the_sum_insured()
    {
        var claim = UnderReview();

        claim.Approve(Officer, MotorPolicy.SumInsured, MotorPolicy, Now);

        Assert.Equal(MotorPolicy.SumInsured, claim.ApprovedAmount);
    }

    [Fact]
    public void Settle_pays_exactly_the_approved_amount()
    {
        var claim = Approved();

        claim.Settle(Officer, Now);

        Assert.Equal(ClaimStatus.Settled, claim.Status);
        Assert.Equal(claim.ApprovedAmount, claim.SettledAmount);
        AssertLastEvent(claim, ClaimEventTypes.ClaimSettled, Officer);
        Assert.Equal(new ClaimSettledData(7_500m, "MYR"), claim.PendingEvents[^1].Data);
    }

    [Theory]
    [InlineData(ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.AwaitingInformation)]
    public void Reject_by_the_assigned_officer_is_allowed_while_open(ClaimStatus from)
    {
        var claim = InStatus(from);

        claim.Reject(Officer, "Not covered.", Now);

        Assert.Equal(ClaimStatus.Rejected, claim.Status);
        Assert.Equal("Not covered.", claim.RejectionReason);
        AssertLastEvent(claim, ClaimEventTypes.ClaimRejected, Officer);
        Assert.Equal(new ClaimRejectedData("Not covered."), claim.PendingEvents[^1].Data);
    }

    [Fact]
    public void Reject_by_any_officer_is_allowed_while_submitted()
    {
        var claim = Submitted();

        claim.Reject(OtherOfficer, "Duplicate of an earlier claim.", Now);

        Assert.Equal(ClaimStatus.Rejected, claim.Status);
    }

    [Fact]
    public void Rejecting_an_unassigned_claim_assigns_it_to_the_rejecting_officer()
    {
        var claim = Submitted();

        claim.Reject(OtherOfficer, "Duplicate of an earlier claim.", Now);

        Assert.Equal(OtherOfficer.Id, claim.AssignedOfficerId);
    }

    [Fact]
    public void Rejecting_an_assigned_claim_keeps_the_assigned_officer()
    {
        var claim = UnderReview();

        claim.Reject(Officer, "Not covered.", Now);

        Assert.Equal(Officer.Id, claim.AssignedOfficerId);
    }

    [Fact]
    public void Full_happy_path_bumps_the_version_once_per_change_and_events_carry_it_as_sequence()
    {
        var claim = Submitted();
        claim.Assign(Officer, Now);
        claim.SetReserve(Officer, 6_000m, Now);
        var request = claim.RequestInformation(Officer, "Photos?", Now);
        claim.ProvideInformation(Claimant, request.Id, "Sent by email", Now);
        claim.Approve(Officer, 5_500m, MotorPolicy, Now);
        claim.Settle(Officer, Now);

        Assert.Equal(7, claim.Version);
        Assert.Equal(7, claim.History.Count);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], claim.PendingEvents.Select(e => e.Sequence));
        Assert.Equal(
            [ClaimEventTypes.ClaimSubmitted, ClaimEventTypes.ClaimAssigned, ClaimEventTypes.ReserveSet,
             ClaimEventTypes.InformationRequested, ClaimEventTypes.InformationProvided,
             ClaimEventTypes.ClaimApproved, ClaimEventTypes.ClaimSettled],
            claim.History.Select(h => h.Type));
    }

    [Fact]
    public void ClearPendingEvents_empties_the_queue_but_keeps_the_history()
    {
        var claim = UnderReview();

        claim.ClearPendingEvents();

        Assert.Empty(claim.PendingEvents);
        Assert.Equal(2, claim.History.Count);
    }

    private static void AssertLastEvent(Claim claim, string type, User actor)
    {
        var audit = claim.History[^1];
        Assert.Equal(type, audit.Type);
        Assert.Equal(actor.Id, audit.ActorId);
        Assert.Equal(claim.Id, audit.ClaimId);

        var pending = claim.PendingEvents[^1];
        Assert.Equal(type, pending.EventType);
        Assert.Equal(claim.Version, pending.Sequence);
    }
}
