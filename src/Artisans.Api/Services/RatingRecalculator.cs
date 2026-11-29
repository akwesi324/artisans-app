using Artisans.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Artisans.Api.Services;

/// <summary>Recomputes an artisan's cached average rating and count after a review change (SR-23).</summary>
public static class RatingRecalculator
{
    public static async Task RecomputeAsync(AppDbContext db, Guid artisanProfileId, CancellationToken ct = default)
    {
        var stats = await db.Reviews
            .Where(r => r.ArtisanProfileId == artisanProfileId)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Avg = g.Average(x => (double)x.Rating) })
            .FirstOrDefaultAsync(ct);

        var artisan = await db.ArtisanProfiles.FirstOrDefaultAsync(a => a.Id == artisanProfileId, ct);
        if (artisan is null) return;

        artisan.RatingCount = stats?.Count ?? 0;
        artisan.AverageRating = stats is null ? 0 : Math.Round(stats.Avg, 2);
        await db.SaveChangesAsync(ct);
    }
}
