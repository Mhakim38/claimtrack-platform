using ClaimTrack.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Persistence;

/// <summary>
/// Fictional demo data for Development only: users (fixed ids, so the sign-in picker and the .http file can
/// rely on them), policies, and claims in mixed statuses so the queue and dashboards show something.
/// Claims are built through the domain methods with back-dated timestamps, so their history, versions and
/// outbox events look exactly like real ones.
/// </summary>
public static class DevSeeder
{
    public static class Ids
    {
        public static readonly Guid Aisyah = Guid.Parse("11111111-0000-0000-0000-000000000001");
        public static readonly Guid Daniel = Guid.Parse("11111111-0000-0000-0000-000000000002");
        public static readonly Guid Farid = Guid.Parse("22222222-0000-0000-0000-000000000001");
        public static readonly Guid Grace = Guid.Parse("22222222-0000-0000-0000-000000000002");
        public static readonly Guid Somchai = Guid.Parse("22222222-0000-0000-0000-000000000003");
        public static readonly Guid MeiLing = Guid.Parse("33333333-0000-0000-0000-000000000001");

        public static readonly Guid AisyahMotorMy = Guid.Parse("44444444-0000-0000-0000-000000000001");
        public static readonly Guid AisyahPropertyId = Guid.Parse("44444444-0000-0000-0000-000000000002");
        public static readonly Guid DanielMotorSg = Guid.Parse("44444444-0000-0000-0000-000000000003");
        public static readonly Guid DanielPropertyHk = Guid.Parse("44444444-0000-0000-0000-000000000004");
        public static readonly Guid DanielMotorThExpired = Guid.Parse("44444444-0000-0000-0000-000000000005");
    }

    public static async Task SeedAsync(ClaimTrackDbContext db, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct))
            return; // already seeded

        var aisyah = new User(Ids.Aisyah, "Aisyah Rahman", Role.Claimant, Market.MY);
        var daniel = new User(Ids.Daniel, "Daniel Tan", Role.Claimant, Market.SG);
        var farid = new User(Ids.Farid, "Farid Ismail", Role.Officer, Market.MY);
        var grace = new User(Ids.Grace, "Grace Lim", Role.Officer, Market.SG);
        var somchai = new User(Ids.Somchai, "Somchai Wong", Role.Officer, Market.TH);
        var meiLing = new User(Ids.MeiLing, "Mei Ling Chua", Role.Manager, Market.SG);
        db.Users.AddRange(aisyah, daniel, farid, grace, somchai, meiLing);

        // Cover periods are relative to today, so the demo keeps working whenever it's run.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var inForceFrom = today.AddDays(-300);
        var inForceTo = today.AddDays(65);
        var aisyahMotor = new Policy(Ids.AisyahMotorMy, "POL-MY-M-10001", aisyah.Id, ClaimType.Motor, Market.MY, 80_000m, inForceFrom, inForceTo);
        var aisyahProperty = new Policy(Ids.AisyahPropertyId, "POL-ID-P-20001", aisyah.Id, ClaimType.Property, Market.ID, 1_500_000_000m, inForceFrom, inForceTo);
        var danielMotor = new Policy(Ids.DanielMotorSg, "POL-SG-M-30001", daniel.Id, ClaimType.Motor, Market.SG, 60_000m, inForceFrom, inForceTo);
        var danielProperty = new Policy(Ids.DanielPropertyHk, "POL-HK-P-40001", daniel.Id, ClaimType.Property, Market.HK, 2_000_000m, inForceFrom, inForceTo);
        // Expired: submitting a recent incident against it shows the 422 "outside the cover period" in the demo.
        var danielExpired = new Policy(Ids.DanielMotorThExpired, "POL-TH-M-50001", daniel.Id, ClaimType.Motor, Market.TH, 900_000m,
            today.AddDays(-500), today.AddDays(-135));
        db.Policies.AddRange(aisyahMotor, aisyahProperty, danielMotor, danielProperty, danielExpired);

        var now = DateTimeOffset.UtcNow;
        DateTimeOffset DaysAgo(double days) => now.AddDays(-days);

        async Task<Claim> Submit(User claimant, Policy policy, double daysAgo, string location, string description, decimal loss)
        {
            var at = DaysAgo(daysAgo);
            var number = await ClaimNumbers.NextAsync(db, policy.Market, at, ct);
            var claim = Claim.Submit(claimant, policy, number, DateOnly.FromDateTime(at.UtcDateTime.AddDays(-2)),
                location, description, loss, at);
            db.Claims.Add(claim);
            return claim;
        }

        // 1. Submitted, waiting for an officer
        await Submit(aisyah, aisyahMotor, 2, "Jalan Tun Razak, Kuala Lumpur", "Side mirror and door scraped in a car park.", 3_200m);

        // 2. Under review with a reserve
        var c2 = await Submit(aisyah, aisyahProperty, 10, "Jakarta Selatan", "Burst pipe flooded the ground floor.", 85_000_000m);
        c2.Assign(somchai, DaysAgo(9));
        c2.SetReserve(somchai, 70_000_000m, DaysAgo(8));

        // 3. Awaiting information from the claimant
        var c3 = await Submit(daniel, danielMotor, 7, "Orchard Road, Singapore", "Rear-ended at a junction, bumper and boot damaged.", 6_500m);
        c3.Assign(grace, DaysAgo(6));
        c3.RequestInformation(grace, "Please share the other driver's vehicle number and the police report reference.", DaysAgo(5));

        // 4. Approved, not yet settled
        var c4 = await Submit(daniel, danielProperty, 20, "Kowloon Tong, Hong Kong", "Typhoon damage to windows and balcony.", 120_000m);
        c4.Assign(grace, DaysAgo(19));
        c4.Approve(grace, 98_000m, danielProperty, DaysAgo(3));

        // 5. Settled
        var c5 = await Submit(aisyah, aisyahMotor, 25, "Shah Alam, Selangor", "Windscreen cracked by debris on the highway.", 1_800m);
        c5.Assign(farid, DaysAgo(24));
        var request = c5.RequestInformation(farid, "Do you have a photo of the windscreen?", DaysAgo(23));
        c5.ProvideInformation(aisyah, request.Id, "Yes, I've emailed two photos.", DaysAgo(22));
        c5.Approve(farid, 1_650m, aisyahMotor, DaysAgo(10));
        c5.Settle(farid, DaysAgo(5));

        // 6. Rejected while still unassigned
        var c6 = await Submit(daniel, danielMotor, 15, "Changi, Singapore", "Scratch on the bonnet.", 900m);
        c6.Reject(somchai, "Duplicate of an earlier claim for the same incident.", DaysAgo(14));

        // 7. Submitted yesterday
        await Submit(daniel, danielProperty, 1, "Sha Tin, Hong Kong", "Kitchen fire damaged cabinets and the ceiling.", 45_000m);

        // 8. Under review, no reserve set yet
        var c8 = await Submit(aisyah, aisyahProperty, 4, "Bandung, West Java", "Roof tiles blown off in a storm.", 12_000_000m);
        c8.Assign(farid, DaysAgo(3));

        // One SaveChanges = one transaction: the database is either fully seeded or not at all.
        await db.SaveChangesAsync(ct);
    }
}
