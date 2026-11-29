using Artisans.Api.Configuration;
using Artisans.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Artisans.Api.Data;

/// <summary>
/// Seeds the trade/area catalogue and a seed admin always, plus a small set of demo artisans,
/// customers, contacts and reviews in Development so search, profiles and metrics are not empty.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, bool isDevelopment)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var adminOpt = services.GetRequiredService<IOptions<AdminSeedOptions>>().Value;

        var trades = await SeedTradesAsync(db);
        var areas = await SeedAreasAsync(db);
        await SeedAdminAsync(db, adminOpt);

        if (isDevelopment && !await db.ArtisanProfiles.AnyAsync())
            await SeedDemoAsync(db, trades, areas);
    }

    private static async Task<Dictionary<string, Trade>> SeedTradesAsync(AppDbContext db)
    {
        if (!await db.Trades.AnyAsync())
        {
            string[][] seed =
            [
                ["Plumber", "plumber"], ["Electrician", "electrician"], ["Carpenter", "carpenter"],
                ["Mason", "mason"], ["Painter", "painter"], ["Welder", "welder"],
                ["Tiler", "tiler"], ["AC Technician", "ac-technician"]
            ];
            db.Trades.AddRange(seed.Select(s => new Trade { Name = s[0], Slug = s[1] }));
            await db.SaveChangesAsync();
        }
        return await db.Trades.ToDictionaryAsync(t => t.Slug);
    }

    private static async Task<List<ServiceArea>> SeedAreasAsync(AppDbContext db)
    {
        if (!await db.ServiceAreas.AnyAsync())
        {
            // A cluster of neighbourhoods so a pilot search always returns real results (Launch Plan 7.1).
            (string Name, string Region, double Lat, double Lng)[] seed =
            [
                ("Osu", "Greater Accra", 5.5560, -0.1820),
                ("Labone", "Greater Accra", 5.5660, -0.1700),
                ("Cantonments", "Greater Accra", 5.5740, -0.1760),
                ("East Legon", "Greater Accra", 5.6360, -0.1660),
                ("Madina", "Greater Accra", 5.6830, -0.1660)
            ];
            db.ServiceAreas.AddRange(seed.Select(s => new ServiceArea
            {
                Name = s.Name, Region = s.Region, Latitude = s.Lat, Longitude = s.Lng
            }));
            await db.SaveChangesAsync();
        }
        return await db.ServiceAreas.ToListAsync();
    }

    private static async Task SeedAdminAsync(AppDbContext db, AdminSeedOptions opt)
    {
        if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin)) return;
        db.Users.Add(new User
        {
            Phone = opt.SeedPhone,
            Role = UserRole.Admin,
            Name = opt.SeedName,
            ConsentAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedDemoAsync(AppDbContext db, Dictionary<string, Trade> trades, List<ServiceArea> areas)
    {
        var now = DateTimeOffset.UtcNow;
        var rng = new Random(7);

        (string Name, string Trade, string Phone, int Years, string Bio)[] demo =
        [
            ("Kwame Mensah", "plumber", "+233200000101", 9, "Leaks, water heaters and full bathroom fit-outs."),
            ("Ama Owusu", "electrician", "+233200000102", 7, "Wiring, fault finding and solar inverter installs."),
            ("Yaw Boateng", "carpenter", "+233200000103", 12, "Doors, wardrobes and custom kitchen cabinets."),
            ("Esi Adjei", "mason", "+233200000104", 15, "Blockwork, plastering and screeding."),
            ("Kofi Darko", "painter", "+233200000105", 6, "Interior and exterior painting, POP finishing."),
            ("Akua Sarpong", "ac-technician", "+233200000106", 8, "Split AC installation, servicing and gas top-up.")
        ];

        var artisans = new List<ArtisanProfile>();
        foreach (var d in demo)
        {
            var area = areas[rng.Next(areas.Count)];
            var user = new User { Phone = d.Phone, Role = UserRole.Artisan, Name = d.Name, ConsentAt = now };
            db.Users.Add(user);
            var profile = new ArtisanProfile
            {
                User = user,
                TradeId = trades[d.Trade].Id,
                ServiceAreaId = area.Id,
                DisplayName = d.Name,
                Bio = d.Bio,
                YearsExperience = d.Years,
                WhatsAppNumber = d.Phone,
                Latitude = area.Latitude + (rng.NextDouble() - 0.5) * 0.02,
                Longitude = area.Longitude + (rng.NextDouble() - 0.5) * 0.02,
                Status = VerificationStatus.Approved,
                IsAvailable = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            artisans.Add(profile);
            db.ArtisanProfiles.Add(profile);
        }

        var customer = new User { Phone = "+233200000200", Role = UserRole.Customer, Name = "Demo Customer", ConsentAt = now };
        db.Users.Add(customer);
        await db.SaveChangesAsync();

        // A few contacts and reviews so ratings and metrics are not blank.
        foreach (var a in artisans.Take(4))
        {
            db.ContactEvents.Add(new ContactEvent { CustomerId = customer.Id, ArtisanProfileId = a.Id, Type = ContactType.WhatsApp, CreatedAt = now.AddDays(-rng.Next(1, 6)) });
            var rating = rng.Next(4, 6);
            db.Reviews.Add(new Review { CustomerId = customer.Id, ArtisanProfileId = a.Id, Rating = rating, Comment = "Prompt and tidy work.", CreatedAt = now.AddDays(-rng.Next(1, 5)) });
            a.RatingCount = 1;
            a.AverageRating = rating;
        }
        await db.SaveChangesAsync();
    }
}
