using static ClaimTrack.Domain.Tests.ClaimFixture;

namespace ClaimTrack.Domain.Tests;

/// <summary>The liability table in docs/domain.md, one row per test.</summary>
public class OutstandingLiabilityTests
{
    [Fact]
    public void Submitted_uses_the_estimated_loss() =>
        Assert.Equal(EstimatedLoss, Submitted().OutstandingLiability());

    [Fact]
    public void Submitted_is_capped_at_the_sum_insured() =>
        Assert.Equal(MotorPolicy.SumInsured, SubmittedWithEstimate(80_000m).OutstandingLiability());

    [Fact]
    public void Under_review_with_a_large_estimate_is_capped_at_the_sum_insured()
    {
        var claim = SubmittedWithEstimate(80_000m);
        claim.Assign(Officer, Now);
        Assert.Equal(MotorPolicy.SumInsured, claim.OutstandingLiability());
    }

    private static Claim SubmittedWithEstimate(decimal estimate) => Claim.Submit(
        Claimant, MotorPolicy, "CLM-MY-2026-000099", new DateOnly(2026, 11, 28), "Ipoh", "Total loss.", estimate, Now);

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
