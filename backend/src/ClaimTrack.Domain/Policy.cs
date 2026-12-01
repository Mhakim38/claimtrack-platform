namespace ClaimTrack.Domain;

/// <summary>What a claim is made against. Seeded and read-only in this system.</summary>
public class Policy
{
    public Guid Id { get; private set; }
    public string PolicyNumber { get; private set; } = "";
    public Guid HolderId { get; private set; }
    public ClaimType Product { get; private set; }
    public Market Market { get; private set; }
    public string Currency { get; private set; } = "";
    public decimal SumInsured { get; private set; }
    public DateOnly InceptionDate { get; private set; }
    public DateOnly ExpiryDate { get; private set; }

    private Policy() { } // EF

    public Policy(Guid id, string policyNumber, Guid holderId, ClaimType product, Market market, decimal sumInsured,
        DateOnly inceptionDate, DateOnly expiryDate)
    {
        Id = id;
        PolicyNumber = policyNumber;
        HolderId = holderId;
        Product = product;
        Market = market;
        Currency = Markets.CurrencyOf(market);
        SumInsured = sumInsured;
        InceptionDate = inceptionDate;
        ExpiryDate = expiryDate;
    }

    /// <summary>True when the date falls inside the cover period (both ends inclusive).</summary>
    public bool Covers(DateOnly date) => date >= InceptionDate && date <= ExpiryDate;
}
