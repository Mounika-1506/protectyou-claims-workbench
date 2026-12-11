using Claims.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(ClaimsDbContext db)
    {
        if (await db.Claims.AnyAsync()) return;

        var rnd = new Random(42); // fixed seed: same data on every machine
        var now = DateTime.UtcNow;

        var adjusters = new[]
        {
            new Adjuster { Name = "Priya Nair", Email = "priya.nair@protectyou.example" },
            new Adjuster { Name = "Arjun Mehta", Email = "arjun.mehta@protectyou.example" },
            new Adjuster { Name = "Sofia Alvarez", Email = "sofia.alvarez@protectyou.example" },
        };

        var claimantNames = new[]
        {
            "Oliver Grant", "Emma Fischer", "Lucas Martin", "Carmen Ortiz", "Jakub Nowak", "Elsa Lindberg",
            "Hannah Wolf", "Mateo Ruiz", "Chloe Bernard", "Piotr Zielinski", "Astrid Berg", "Noah Williams",
        };
        var claimants = claimantNames.Select((n, i) => new Claimant
        {
            Name = n,
            Email = $"{n.ToLower().Replace(' ', '.')}@mail.example",
            Phone = $"+44 7700 90{i:D4}",
        }).ToArray();

        var markets = new[]
        {
            (Market.UnitedKingdom, "GBP"), (Market.Germany, "EUR"), (Market.France, "EUR"),
            (Market.Spain, "EUR"), (Market.Poland, "PLN"), (Market.Sweden, "SEK"),
        };

        var statusPool = new[]
        {
            ClaimStatus.New, ClaimStatus.New, ClaimStatus.New,
            ClaimStatus.UnderReview, ClaimStatus.UnderReview, ClaimStatus.UnderReview, ClaimStatus.UnderReview,
            ClaimStatus.AwaitingDocuments, ClaimStatus.AwaitingDocuments, ClaimStatus.AwaitingDocuments,
            ClaimStatus.Approved, ClaimStatus.Approved,
            ClaimStatus.Rejected, ClaimStatus.Settled, ClaimStatus.Closed,
        };

        var motorText = new[]
        {
            "Rear-end collision at traffic lights, bumper and boot damage.",
            "Windscreen cracked by road debris on the motorway.",
            "Parked vehicle struck by another driver, side panel damage.",
            "Low-speed collision in a car park, front wing damage.",
        };
        var propertyText = new[]
        {
            "Burst pipe in kitchen caused water damage to flooring.",
            "Storm damage to roof tiles, water ingress in loft.",
            "Kitchen fire, smoke damage to adjoining rooms.",
            "Break-in through rear door, forced lock and stolen electronics.",
        };

        var claims = new List<Claim>();
        for (var i = 1; i <= 30; i++)
        {
            var (market, currency) = markets[rnd.Next(markets.Length)];
            var type = rnd.Next(2) == 0 ? ClaimType.Motor : ClaimType.Property;
            var status = statusPool[rnd.Next(statusPool.Length)];
            var reserve = rnd.Next(4, 120) * 500m;

            var paid = status switch
            {
                ClaimStatus.Approved => Math.Round(reserve * rnd.Next(0, 6) / 10m, 2),
                ClaimStatus.Settled or ClaimStatus.Closed => reserve,
                _ => 0m,
            };

            var reported = now.AddDays(-rnd.Next(1, 45));
            var isOpen = status is ClaimStatus.New or ClaimStatus.UnderReview or ClaimStatus.AwaitingDocuments;
            var sla = isOpen ? now.AddDays(rnd.Next(-5, 8)) : reported.AddDays(14);

            var claim = new Claim
            {
                ClaimNumber = $"CLM-2026-{i:D4}",
                Policy = new Policy
                {
                    PolicyNumber = $"POL-{market.ToString()[..2].ToUpper()}-{1000 + i}",
                    Type = type,
                    Market = market,
                    CoverageLimit = Math.Max(reserve * 3, 50000m),
                    Currency = currency,
                },
                Claimant = claimants[rnd.Next(claimants.Length)],
                Adjuster = adjusters[rnd.Next(adjusters.Length)],
                Type = type,
                Status = status,
                Priority = (ClaimPriority)rnd.Next(0, 4),
                ReportedDate = reported,
                LossDate = reported.AddDays(-rnd.Next(1, 6)),
                SlaDueDate = sla,
                Description = type == ClaimType.Motor
                    ? motorText[rnd.Next(motorText.Length)]
                    : propertyText[rnd.Next(propertyText.Length)],
                ReserveAmount = reserve,
                PaidAmount = paid,
                Currency = currency,
            };

            claim.Events.Add(new ClaimEvent
            {
                Type = ClaimEventType.Note,
                Text = "Claim registered.",
                ActorName = "System",
                CreatedAt = reported,
            });
            if (status != ClaimStatus.New)
            {
                claim.Events.Add(new ClaimEvent
                {
                    Type = ClaimEventType.StatusChange,
                    Text = $"Status changed to {status}.",
                    ActorName = claim.Adjuster.Name,
                    CreatedAt = reported.AddDays(1),
                });
            }

            claims.Add(claim);
        }

        db.Claims.AddRange(claims);
        await db.SaveChangesAsync();
    }
}