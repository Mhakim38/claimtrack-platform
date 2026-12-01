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

    private Policy() { } // EF

    public Policy(Guid id, string policyNumber, Guid holderId, ClaimType product, Market market, decimal sumInsured)
    {
        Id = id;
        PolicyNumber = policyNumber;
        HolderId = holderId;
        Product = product;
        Market = market;
        Currency = Markets.CurrencyOf(market);
        SumInsured = sumInsured;
    }
}
