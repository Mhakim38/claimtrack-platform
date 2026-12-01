using ClaimTrack.Domain;

namespace ClaimTrack.Domain.Tests;

/// <summary>Builds claims in any lifecycle status, so each test can start where it needs to.</summary>
internal static class ClaimFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    public static readonly User Claimant = new(Guid.NewGuid(), "Test Claimant", Role.Claimant, Market.MY);
    public static readonly User OtherClaimant = new(Guid.NewGuid(), "Other Claimant", Role.Claimant, Market.MY);
    public static readonly User Officer = new(Guid.NewGuid(), "Test Officer", Role.Officer, Market.MY);
    public static readonly User OtherOfficer = new(Guid.NewGuid(), "Other Officer", Role.Officer, Market.MY);
    public static readonly User Manager = new(Guid.NewGuid(), "Test Manager", Role.Manager, Market.MY);

    public static readonly Policy MotorPolicy = new(Guid.NewGuid(), "POL-MY-0001", Claimant.Id, ClaimType.Motor, Market.MY, 50_000m,
        new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

    public const decimal EstimatedLoss = 8_000m;

    public static Claim Submitted() => Claim.Submit(
        Claimant, MotorPolicy, "CLM-MY-2026-000001", new DateOnly(2026, 11, 28), "Jalan Ampang, Kuala Lumpur",
        "Rear-ended at a traffic light.", EstimatedLoss, Now);

    public static Claim UnderReview()
    {
        var claim = Submitted();
        claim.Assign(Officer, Now);
        return claim;
    }

    public static Claim AwaitingInformation()
    {
        var claim = UnderReview();
        claim.RequestInformation(Officer, "Please upload the police report number.", Now);
        return claim;
    }

    public static Claim Approved()
    {
        var claim = UnderReview();
        claim.Approve(Officer, 7_500m, MotorPolicy, Now);
        return claim;
    }

    public static Claim Settled()
    {
        var claim = Approved();
        claim.Settle(Officer, Now);
        return claim;
    }

    public static Claim Rejected()
    {
        var claim = UnderReview();
        claim.Reject(Officer, "Not covered by the policy.", Now);
        return claim;
    }

    public static Claim InStatus(ClaimStatus status) => status switch
    {
        ClaimStatus.Submitted => Submitted(),
        ClaimStatus.UnderReview => UnderReview(),
        ClaimStatus.AwaitingInformation => AwaitingInformation(),
        ClaimStatus.Approved => Approved(),
        ClaimStatus.Settled => Settled(),
        ClaimStatus.Rejected => Rejected(),
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}
