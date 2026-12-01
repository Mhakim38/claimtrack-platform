using ClaimTrack.Api.Claims;
using ClaimTrack.Domain;

namespace ClaimTrack.Api.Tests.Claims;

/// <summary>Query filters take exactly one enum value, by name.</summary>
public class EnumFilterTests
{
    [Theory]
    [InlineData("UnderReview", ClaimStatus.UnderReview)]
    [InlineData("underreview", ClaimStatus.UnderReview)]
    [InlineData("Settled", ClaimStatus.Settled)]
    public void Accepts_one_name_case_insensitively(string value, ClaimStatus expected)
    {
        Assert.True(ClaimEndpoints.TryParseName<ClaimStatus>(value, out var status));
        Assert.Equal(expected, status);
    }

    [Theory]
    [InlineData("Submitted,UnderReview")] // Enum.TryParse would combine these into one value
    [InlineData("Submitted, Approved")]
    [InlineData("99")]
    [InlineData("1")]
    [InlineData("Nope")]
    [InlineData("")]
    public void Refuses_lists_numbers_and_unknown_names(string value) =>
        Assert.False(ClaimEndpoints.TryParseName<ClaimStatus>(value, out _));
}
