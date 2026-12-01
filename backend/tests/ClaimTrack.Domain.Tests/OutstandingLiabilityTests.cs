using static ClaimTrack.Domain.Tests.ClaimFixture;

namespace ClaimTrack.Domain.Tests;

/// <summary>The liability table in docs/domain.md, one row per test.</summary>
public class OutstandingLiabilityTests
{
    [Fact]
    public void Submitted_uses_the_estimated_loss() =>
        Assert.Equal(EstimatedLoss, Submitted().OutstandingLiability());

    [Fact]
    public void Under_review_uses_the_reserve_which_starts_at_the_estimate() =>
        Assert.Equal(EstimatedLoss, UnderReview().OutstandingLiability());

    [Fact]
    public void Under_review_uses_the_reserve_once_set()
    {
        var claim = UnderReview();
        claim.SetReserve(Officer, 3_200m, Now);
        Assert.Equal(3_200m, claim.OutstandingLiability());
    }

    [Fact]
    public void Awaiting_information_uses_the_reserve()
    {
        var claim = UnderReview();
        claim.SetReserve(Officer, 4_100m, Now);
        claim.RequestInformation(Officer, "Receipts?", Now);
        Assert.Equal(4_100m, claim.OutstandingLiability());
    }

    [Fact]
    public void Approved_uses_the_approved_amount() =>
        Assert.Equal(7_500m, Approved().OutstandingLiability());

    [Theory]
    [InlineData(ClaimStatus.Settled)]
    [InlineData(ClaimStatus.Rejected)]
    public void Closed_claims_owe_nothing(ClaimStatus status) =>
        Assert.Equal(0m, InStatus(status).OutstandingLiability());
}
