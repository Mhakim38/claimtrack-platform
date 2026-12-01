using static ClaimTrack.Domain.Tests.ClaimFixture;

namespace ClaimTrack.Domain.Tests;

/// <summary>Every action from every status it's NOT allowed in must throw, and leave the claim untouched.</summary>
public class ClaimForbiddenTransitionTests
{
    public static TheoryData<ClaimStatus> NotSubmitted => Except(ClaimStatus.Submitted);
    public static TheoryData<ClaimStatus> NotUnderReview => Except(ClaimStatus.UnderReview);
    public static TheoryData<ClaimStatus> NotReservable => Except(ClaimStatus.UnderReview, ClaimStatus.AwaitingInformation);
    public static TheoryData<ClaimStatus> NotAwaitingInformation => Except(ClaimStatus.AwaitingInformation);
    public static TheoryData<ClaimStatus> NotApproved => Except(ClaimStatus.Approved);
    public static TheoryData<ClaimStatus> NotRejectable =>
        Except(ClaimStatus.Submitted, ClaimStatus.UnderReview, ClaimStatus.AwaitingInformation);

    [Theory, MemberData(nameof(NotSubmitted))]
    public void Assign_is_only_allowed_from_submitted(ClaimStatus from) =>
        AssertRefused(from, c => c.Assign(Officer, Now));

    [Theory, MemberData(nameof(NotReservable))]
    public void SetReserve_is_only_allowed_under_review_or_awaiting_information(ClaimStatus from) =>
        AssertRefused(from, c => c.SetReserve(Officer, 100m, Now));

    [Theory, MemberData(nameof(NotUnderReview))]
    public void RequestInformation_is_only_allowed_under_review(ClaimStatus from) =>
        AssertRefused(from, c => c.RequestInformation(Officer, "Anything?", Now));

    [Theory, MemberData(nameof(NotAwaitingInformation))]
    public void ProvideInformation_is_only_allowed_while_awaiting_information(ClaimStatus from) =>
        AssertRefused(from, c => c.ProvideInformation(Claimant, Guid.NewGuid(), "Answer", Now));

    [Theory, MemberData(nameof(NotUnderReview))]
    public void Approve_is_only_allowed_under_review(ClaimStatus from) =>
        AssertRefused(from, c => c.Approve(Officer, 100m, MotorPolicy, Now));

    [Theory, MemberData(nameof(NotApproved))]
    public void Settle_is_only_allowed_when_approved(ClaimStatus from) =>
        AssertRefused(from, c => c.Settle(Officer, Now));

    [Theory, MemberData(nameof(NotRejectable))]
    public void Reject_is_not_allowed_once_approved_or_closed(ClaimStatus from) =>
        AssertRefused(from, c => c.Reject(Officer, "Reason", Now));

    [Fact]
    public void Assign_fails_when_another_officer_already_has_the_claim()
    {
        var claim = UnderReview();

        var ex = Assert.Throws<InvalidTransitionException>(() => claim.Assign(OtherOfficer, Now));

        Assert.Contains("already been assigned", ex.Message);
        Assert.Equal(Officer.Id, claim.AssignedOfficerId);
    }

    private static void AssertRefused(ClaimStatus from, Action<Claim> action)
    {
        var claim = InStatus(from);
        var versionBefore = claim.Version;
        var eventsBefore = claim.PendingEvents.Count;

        Assert.Throws<InvalidTransitionException>(() => action(claim));

        Assert.Equal(from, claim.Status);
        Assert.Equal(versionBefore, claim.Version);
        Assert.Equal(eventsBefore, claim.PendingEvents.Count);
    }

    private static TheoryData<ClaimStatus> Except(params ClaimStatus[] allowed)
    {
        var data = new TheoryData<ClaimStatus>();
        foreach (var status in Enum.GetValues<ClaimStatus>().Except(allowed))
            data.Add(status);
        return data;
    }
}
