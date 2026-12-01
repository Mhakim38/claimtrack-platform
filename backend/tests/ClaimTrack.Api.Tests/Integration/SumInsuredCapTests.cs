using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Tests.Integration;

/// <summary>The insurer never owes more than the sum insured (80,000 on the motor policy used here).</summary>
public class SumInsuredCapTests(ApiFixture api) : ApiTest(api)
{
    private const decimal SumInsured = 80_000m;

    [Fact]
    public async Task A_loss_above_cover_is_kept_as_entered_but_the_starting_reserve_is_capped()
    {
        var id = await SubmitAsync(estimatedLoss: 100_000m);

        var claim = await GetClaimAsync(id);

        Assert.Equal(100_000m, claim.GetProperty("estimatedLoss").GetDecimal());
        Assert.Equal(SumInsured, claim.GetProperty("reserveAmount").GetDecimal());
        var submitted = JsonDocument.Parse(Assert.Single(await OutboxRowsAsync(id)).Payload).RootElement;
        Assert.Equal(100_000m, submitted.GetProperty("data").GetProperty("estimatedLoss").GetDecimal());
    }

    [Fact]
    public async Task Exposure_counts_a_loss_above_cover_only_up_to_the_sum_insured()
    {
        var start = await MyrOutstandingAsync();

        var id = await SubmitAsync(estimatedLoss: 100_000m);
        Assert.Equal(start + SumInsured, await MyrOutstandingAsync()); // Submitted

        await AssignAsync(id);
        Assert.Equal(start + SumInsured, await MyrOutstandingAsync()); // UnderReview
    }

    [Fact]
    public async Task A_reserve_equal_to_the_sum_insured_is_accepted()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);

        var claim = await SetReserveAsync(id, SumInsured);

        Assert.Equal(SumInsured, claim.GetProperty("reserveAmount").GetDecimal());
    }

    [Fact]
    public async Task A_reserve_above_the_sum_insured_is_422()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);

        var response = await SendAsync(Officer, HttpMethod.Put, $"/claims/{id}/reserve", new { amount = SumInsured + 0.01m });

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "amount");
        Assert.Equal(1_000m, (await GetClaimAsync(id)).GetProperty("reserveAmount").GetDecimal());
    }

    [Fact]
    public async Task A_claim_keeps_the_sum_insured_it_was_submitted_under()
    {
        var id = await SubmitAsync();
        await AssignAsync(id);
        try
        {
            await SetPolicySumInsuredAsync(10m);

            var claim = await ApproveAsync(id, 500m);

            Assert.Equal(SumInsured, claim.GetProperty("sumInsured").GetDecimal());
        }
        finally
        {
            await SetPolicySumInsuredAsync(SumInsured);
        }
    }

    private Task<int> SetPolicySumInsuredAsync(decimal amount) => Api.QueryAsync(db => db.Database.ExecuteSqlAsync(
        $"UPDATE claims.policies SET sum_insured = {amount} WHERE id = {MotorPolicy}"));

    private async Task<decimal> MyrOutstandingAsync()
    {
        var all = await ReadAsync(await SendAsync(Officer, HttpMethod.Get, "/dashboard/exposure"));
        return all.EnumerateArray()
            .Where(c => c.GetProperty("currency").GetString() == "MYR")
            .Sum(c => c.GetProperty("outstanding").GetDecimal());
    }
}
