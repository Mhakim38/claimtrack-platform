using static ClaimTrack.Domain.Tests.ClaimFixture;

namespace ClaimTrack.Domain.Tests;

/// <summary>Input rules (422) and who-may-act rules (403).</summary>
public class ClaimRuleTests
{
    // ---- Submit ----

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Submit_requires_a_positive_estimated_loss(decimal loss) =>
        Assert.Throws<BusinessRuleException>(() => Submit(estimatedLoss: loss));

    [Fact]
    public void Submit_allows_an_estimate_above_the_sum_insured() =>
        Assert.Equal(ClaimStatus.Submitted, Submit(estimatedLoss: MotorPolicy.SumInsured * 2).Status);

    [Fact]
    public void Submit_rejects_an_incident_date_more_than_one_day_after_utc_today() =>
        Assert.Throws<BusinessRuleException>(() => Submit(incidentDate: new DateOnly(2026, 12, 3)));

    [Theory]
    [InlineData(1)] // UTC today
    [InlineData(2)] // UTC tomorrow: already "today" for a claimant in UTC+8 late in the evening
    public void Submit_allows_an_incident_up_to_utc_today_plus_one_day(int day) =>
        Assert.Equal(ClaimStatus.Submitted, Submit(incidentDate: new DateOnly(2026, 12, day)).Status);

    private static readonly Policy FirstHalfOf2026 = new(Guid.NewGuid(), "POL-MY-M-H1", Claimant.Id, ClaimType.Motor,
        Market.MY, 50_000m, new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30));

    [Fact]
    public void Submit_rejects_an_incident_before_the_policy_started()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => SubmitOn(FirstHalfOf2026, new DateOnly(2025, 12, 31)));
        Assert.Contains("cover period", ex.Message);
    }

    [Fact]
    public void Submit_rejects_an_incident_after_the_policy_expired()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => SubmitOn(FirstHalfOf2026, new DateOnly(2026, 7, 1)));
        Assert.Contains("cover period", ex.Message);
    }

    [Theory]
    [InlineData(1, 1)]   // first day of cover
    [InlineData(6, 30)]  // last day of cover
    public void Submit_allows_the_first_and_last_day_of_cover(int m, int d) =>
        Assert.Equal(ClaimStatus.Submitted, SubmitOn(FirstHalfOf2026, new DateOnly(2026, m, d)).Status);

    private static Claim SubmitOn(Policy policy, DateOnly incidentDate) =>
        Claim.Submit(Claimant, policy, "CLM-MY-2026-000010", incidentDate, "Ipoh", "Dent on the door.", 500m, Now);

    [Theory]
    [InlineData("", "Description")]
    [InlineData("   ", "Description")]
    [InlineData("Somewhere", "")]
    public void Submit_requires_location_and_description(string location, string description) =>
        Assert.Throws<BusinessRuleException>(() => Submit(location: location, description: description));

    [Fact]
    public void Submit_rejects_an_overlong_description() =>
        Assert.Throws<BusinessRuleException>(() => Submit(description: new string('x', Claim.MaxTextLength + 1)));

    [Fact]
    public void Submit_refuses_a_NUL_character_in_text()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => Submit(description: "Broken\0glass"));
        Assert.Equal("description", ex.Field);
    }

    [Fact]
    public void Officer_and_claimant_text_refuses_NUL_and_overlong_values()
    {
        var tooLong = new string('x', Claim.MaxTextLength + 1);
        Assert.Throws<BusinessRuleException>(() => UnderReview().RequestInformation(Officer, "Why\0?", Now));
        Assert.Throws<BusinessRuleException>(() => UnderReview().RequestInformation(Officer, tooLong, Now));
        Assert.Throws<BusinessRuleException>(() => UnderReview().Reject(Officer, tooLong, Now));
        var claim = AwaitingInformation();
        Assert.Throws<BusinessRuleException>(() => claim.ProvideInformation(Claimant, claim.OpenInformationRequest!.Id, tooLong, Now));
    }

    [Fact]
    public void Managers_and_claimants_cannot_settle()
    {
        Assert.Throws<NotAllowedException>(() => Approved().Settle(Manager, Now));
        Assert.Throws<NotAllowedException>(() => Approved().Settle(Claimant, Now));
    }

    [Fact]
    public void Submit_requires_the_claimant_to_hold_the_policy() =>
        Assert.Throws<BusinessRuleException>(() => Submit(claimant: OtherClaimant));

    [Fact]
    public void Submit_is_only_for_claimants() =>
        Assert.Throws<NotAllowedException>(() => Submit(claimant: Officer));

    // ---- Officer actions: values ----

    [Fact]
    public void SetReserve_rejects_a_negative_amount()
    {
        var claim = UnderReview();
        Assert.Throws<BusinessRuleException>(() => claim.SetReserve(Officer, -0.01m, Now));
        Assert.Equal(EstimatedLoss, claim.ReserveAmount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(50_000.01)]
    public void Approve_requires_more_than_zero_and_at_most_the_sum_insured(decimal amount)
    {
        var claim = UnderReview();
        Assert.Throws<BusinessRuleException>(() => claim.Approve(Officer, amount, Now));
        Assert.Equal(ClaimStatus.UnderReview, claim.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RequestInformation_requires_a_question(string question) =>
        Assert.Throws<BusinessRuleException>(() => UnderReview().RequestInformation(Officer, question, Now));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Reject_requires_a_reason(string reason) =>
        Assert.Throws<BusinessRuleException>(() => UnderReview().Reject(Officer, reason, Now));

    [Fact]
    public void ProvideInformation_requires_a_response()
    {
        var claim = AwaitingInformation();
        Assert.Throws<BusinessRuleException>(() => claim.ProvideInformation(Claimant, claim.OpenInformationRequest!.Id, " ", Now));
    }

    // ---- Money: 2 decimals, upper bound (one guard for every amount) ----

    public static TheoryData<decimal> BadPrecision => [0.001m, 99.999m, 1_000.005m];

    [Theory, MemberData(nameof(BadPrecision))]
    public void Submit_refuses_more_than_two_decimals(decimal loss)
    {
        var ex = Assert.Throws<BusinessRuleException>(() => Submit(estimatedLoss: loss));
        Assert.Equal("estimatedLoss", ex.Field);
    }

    [Theory, MemberData(nameof(BadPrecision))]
    public void SetReserve_refuses_more_than_two_decimals(decimal amount)
    {
        var claim = UnderReview();
        var ex = Assert.Throws<BusinessRuleException>(() => claim.SetReserve(Officer, amount, Now));
        Assert.Equal("amount", ex.Field);
        Assert.Equal(EstimatedLoss, claim.ReserveAmount);
    }

    [Theory, MemberData(nameof(BadPrecision))]
    public void Approve_refuses_more_than_two_decimals(decimal amount)
    {
        var claim = UnderReview();
        Assert.Throws<BusinessRuleException>(() => claim.Approve(Officer, amount, Now));
        Assert.Null(claim.ApprovedAmount);
    }

    [Fact]
    public void Two_decimals_and_trailing_zeros_are_fine()
    {
        var claim = UnderReview();
        claim.SetReserve(Officer, 1_234.50m, Now);
        claim.Approve(Officer, 1_234.5m, Now);
        Assert.Equal(1_234.5m, claim.ApprovedAmount);
        Assert.Equal("Approved for 1,234.50 MYR", claim.History[^1].Detail);
    }

    [Fact]
    public void Submit_refuses_an_amount_above_the_maximum()
    {
        Assert.Throws<BusinessRuleException>(() => Submit(estimatedLoss: Claim.MaxAmount + 0.01m));
        Assert.Throws<BusinessRuleException>(() => Submit(estimatedLoss: 1e17m));
        Assert.Equal(ClaimStatus.Submitted, Submit(estimatedLoss: Claim.MaxAmount).Status);
    }

    // ---- Caps at the sum insured (50,000 on the fixture policy) ----

    [Fact]
    public void SetReserve_cannot_exceed_the_sum_insured()
    {
        var claim = UnderReview();
        var ex = Assert.Throws<BusinessRuleException>(() => claim.SetReserve(Officer, MotorPolicy.SumInsured + 0.01m, Now));
        Assert.Equal("amount", ex.Field);
    }

    [Fact]
    public void SetReserve_allows_exactly_the_sum_insured()
    {
        var claim = UnderReview();
        claim.SetReserve(Officer, MotorPolicy.SumInsured, Now);
        Assert.Equal(MotorPolicy.SumInsured, claim.ReserveAmount);
    }

    [Fact]
    public void An_estimate_above_the_sum_insured_is_kept_but_the_starting_reserve_is_capped()
    {
        var claim = Submit(estimatedLoss: 80_000m);
        Assert.Equal(80_000m, claim.EstimatedLoss);
        Assert.Equal(MotorPolicy.SumInsured, claim.ReserveAmount);
    }

    // ---- Information requests ----

    [Fact]
    public void Only_one_information_request_can_be_open_at_a_time()
    {
        // While a request is open the claim is AwaitingInformation, so asking again is refused.
        var claim = AwaitingInformation();
        Assert.Throws<InvalidTransitionException>(() => claim.RequestInformation(Officer, "Another?", Now));
        Assert.Single(claim.InformationRequests);
    }

    [Fact]
    public void ProvideInformation_must_answer_the_open_request()
    {
        var claim = AwaitingInformation();
        Assert.Throws<InvalidTransitionException>(() => claim.ProvideInformation(Claimant, Guid.NewGuid(), "Answer", Now));
    }

    // ---- Who may act ----

    [Fact]
    public void Only_the_owning_claimant_can_respond()
    {
        var claim = AwaitingInformation();
        var requestId = claim.OpenInformationRequest!.Id;
        Assert.Throws<NotAllowedException>(() => claim.ProvideInformation(OtherClaimant, requestId, "Answer", Now));
        Assert.Throws<NotAllowedException>(() => claim.ProvideInformation(Officer, requestId, "Answer", Now));
    }

    public static TheoryData<string> OfficerActions => ["reserve", "request", "approve", "reject"];

    [Theory, MemberData(nameof(OfficerActions))]
    public void Officer_actions_after_assignment_are_for_the_assigned_officer_only(string action)
    {
        var claim = UnderReview();
        Assert.Throws<NotAllowedException>(() => Act(claim, action, OtherOfficer));
    }

    [Fact]
    public void Settle_is_for_the_assigned_officer_only() =>
        Assert.Throws<NotAllowedException>(() => Approved().Settle(OtherOfficer, Now));

    [Theory, MemberData(nameof(OfficerActions))]
    public void Managers_and_claimants_cannot_do_officer_actions(string action)
    {
        Assert.Throws<NotAllowedException>(() => Act(UnderReview(), action, Manager));
        Assert.Throws<NotAllowedException>(() => Act(UnderReview(), action, Claimant));
    }

    [Fact]
    public void Managers_and_claimants_cannot_assign()
    {
        Assert.Throws<NotAllowedException>(() => Submitted().Assign(Manager, Now));
        Assert.Throws<NotAllowedException>(() => Submitted().Assign(Claimant, Now));
    }

    private static void Act(Claim claim, string action, User actor)
    {
        switch (action)
        {
            case "reserve": claim.SetReserve(actor, 100m, Now); break;
            case "request": claim.RequestInformation(actor, "Question?", Now); break;
            case "approve": claim.Approve(actor, 100m, Now); break;
            case "reject": claim.Reject(actor, "Reason", Now); break;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private static Claim Submit(
        User? claimant = null, DateOnly? incidentDate = null, string location = "Kuala Lumpur",
        string description = "Water damage in the kitchen.", decimal estimatedLoss = 1_000m) =>
        Claim.Submit(claimant ?? Claimant, MotorPolicy, "CLM-MY-2026-000002", incidentDate ?? new DateOnly(2026, 11, 30),
            location, description, estimatedLoss, Now);
}
