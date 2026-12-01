namespace ClaimTrack.Domain;

public enum Role { Claimant, Officer, Manager }

public enum Market { SG, MY, HK, TH, ID, PH }

/// <summary>Policy product and claim type (a claim takes the type of its policy).</summary>
public enum ClaimType { Motor, Property }

public enum ClaimStatus { Submitted, UnderReview, AwaitingInformation, Approved, Settled, Rejected }

public enum InformationRequestStatus { Open, Answered }

public static class Markets
{
    /// <summary>Each market trades in one currency (docs/domain.md).</summary>
    public static string CurrencyOf(Market market) => market switch
    {
        Market.SG => "SGD",
        Market.MY => "MYR",
        Market.HK => "HKD",
        Market.TH => "THB",
        Market.ID => "IDR",
        Market.PH => "PHP",
        _ => throw new ArgumentOutOfRangeException(nameof(market), market, null),
    };
}
