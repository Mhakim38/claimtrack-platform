namespace ClaimTrack.Domain;

public class User
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public Role Role { get; private set; }
    public Market Market { get; private set; }

    private User() { } // EF

    public User(Guid id, string name, Role role, Market market)
    {
        Id = id;
        Name = name;
        Role = role;
        Market = market;
    }
}
