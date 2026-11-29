using Artisans.Api.Auth;
using Artisans.Api.Data;
using Artisans.Api.Domain;
using Artisans.Api.Dtos;
using Artisans.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Artisans.Api.Controllers;

/// <summary>Public discovery of artisans, plus the customer actions of contacting and reviewing them.</summary>
[ApiController]
[Route("api/artisans")]
public class ArtisansController(AppDbContext db, CurrentUser current, IClock clock) : ControllerBase
{
    /// <summary>
    /// Search approved, available artisans (SR-10, SR-12). Sorts by distance when a location or area
    /// is given (SR-13), otherwise by rating. Filters by trade, area and minimum rating (SR-14).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? trade,
        [FromQuery] Guid? areaId,
        [FromQuery] double? lat,
        [FromQuery] double? lng,
        [FromQuery] double? minRating,
        [FromQuery] string sort = "distance",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = db.ArtisanProfiles
            .Include(a => a.Trade)
            .Include(a => a.ServiceArea)
            .Include(a => a.Photos)
            .Where(a => a.Status == VerificationStatus.Approved && a.IsAvailable);

        if (!string.IsNullOrWhiteSpace(trade))
        {
            query = Guid.TryParse(trade, out var tradeId)
                ? query.Where(a => a.TradeId == tradeId)
                : query.Where(a => a.Trade.Slug == trade);
        }

        if (areaId is { } aid)
            query = query.Where(a => a.ServiceAreaId == aid);

        if (minRating is { } mr)
            query = query.Where(a => a.AverageRating >= mr);

        var candidates = await query.ToListAsync(ct);

        // Decide the origin point: explicit coordinates win, else the chosen area's centroid (SR-13).
        (double lat, double lng)? origin = null;
        if (lat is { } la && lng is { } lo && GeoDistance.IsValidLat(la) && GeoDistance.IsValidLon(lo))
            origin = (la, lo);
        else if (areaId is { } a2 && candidates.FirstOrDefault()?.ServiceArea is { } area && area.Id == a2)
            origin = (area.Latitude, area.Longitude);

        var withDistance = candidates
            .Select(a => (Artisan: a, Distance: origin is { } o ? GeoDistance.Km(o.lat, o.lng, a.Latitude, a.Longitude) : (double?)null))
            .ToList();

        withDistance = (sort.ToLowerInvariant() switch
        {
            "rating" => withDistance.OrderByDescending(x => x.Artisan.AverageRating).ThenByDescending(x => x.Artisan.RatingCount),
            _ when origin is not null => withDistance.OrderBy(x => x.Distance ?? double.MaxValue).ThenByDescending(x => x.Artisan.AverageRating),
            _ => withDistance.OrderByDescending(x => x.Artisan.AverageRating).ThenByDescending(x => x.Artisan.RatingCount)
        }).ToList();

        var total = withDistance.Count;
        var items = withDistance
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => Mapper.Card(x.Artisan, x.Distance))
            .ToList();

        db.SearchEvents.Add(new SearchEvent
        {
            CustomerId = current.IdOrNull,
            TradeSlug = trade,
            ServiceAreaId = areaId,
            ResultCount = total,
            CreatedAt = clock.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return Ok(new { total, page, pageSize, items });
    }

    /// <summary>The full public profile (SR-5). Counts a view unless it is the owner looking (SR-19).</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, [FromQuery] double? lat, [FromQuery] double? lng, CancellationToken ct)
    {
        var artisan = await db.ArtisanProfiles
            .Include(a => a.Trade)
            .Include(a => a.ServiceArea)
            .Include(a => a.Photos)
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (artisan is null || artisan.Status != VerificationStatus.Approved)
            return NotFound(new { error = "Artisan not found." });

        if (current.IdOrNull != artisan.UserId)
        {
            artisan.ProfileViewCount++;
            await db.SaveChangesAsync(ct);
        }

        var reviews = await db.Reviews
            .Include(r => r.Customer)
            .Where(r => r.ArtisanProfileId == id)
            .OrderByDescending(r => r.CreatedAt)
            .Take(20)
            .ToListAsync(ct);

        double? distance = lat is { } la && lng is { } lo && GeoDistance.IsValidLat(la) && GeoDistance.IsValidLon(lo)
            ? GeoDistance.Km(la, lo, artisan.Latitude, artisan.Longitude)
            : null;

        return Ok(Mapper.Detail(artisan, distance, reviews));
    }

    [HttpGet("{id:guid}/reviews")]
    public async Task<IActionResult> Reviews(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var baseQuery = db.Reviews.Where(r => r.ArtisanProfileId == id);
        var total = await baseQuery.CountAsync(ct);
        var reviews = await baseQuery
            .Include(r => r.Customer)
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return Ok(new { total, page, pageSize, items = reviews.Select(Mapper.Review) });
    }

    /// <summary>Log a Call or WhatsApp tap and return the number to open (SR-17, SR-18).</summary>
    [Authorize(Roles = "Customer")]
    [HttpPost("{id:guid}/contact")]
    public async Task<IActionResult> Contact(Guid id, ContactDto dto, CancellationToken ct)
    {
        var artisan = await db.ArtisanProfiles
            .Include(a => a.User)
            .FirstOrDefaultAsync(a => a.Id == id, ct);
        if (artisan is null || artisan.Status != VerificationStatus.Approved)
            return NotFound(new { error = "Artisan not found." });

        var contact = new ContactEvent
        {
            CustomerId = current.Id,
            ArtisanProfileId = id,
            Type = dto.Type,
            CreatedAt = clock.UtcNow
        };
        db.ContactEvents.Add(contact);
        await db.SaveChangesAsync(ct);

        var number = dto.Type == ContactType.WhatsApp ? artisan.WhatsAppNumber : artisan.User.Phone;
        var waLink = dto.Type == ContactType.WhatsApp ? Mapper.WhatsAppLink(artisan.WhatsAppNumber) : null;
        return Ok(new ContactResultDto(contact.Id, dto.Type, number, waLink));
    }

    /// <summary>
    /// Leave a rating. Allowed only for a customer who has a logged contact with this artisan (SR-20)
    /// and only once per artisan (SR-21). Recomputes the cached average (SR-23).
    /// </summary>
    [Authorize(Roles = "Customer")]
    [HttpPost("{id:guid}/reviews")]
    public async Task<IActionResult> CreateReview(Guid id, CreateReviewDto dto, CancellationToken ct)
    {
        var artisan = await db.ArtisanProfiles.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (artisan is null) return NotFound(new { error = "Artisan not found." });

        var hasContacted = await db.ContactEvents.AnyAsync(c => c.ArtisanProfileId == id && c.CustomerId == current.Id, ct);
        if (!hasContacted)
            return StatusCode(403, new { error = "You can only review an artisan you have contacted." });

        if (await db.Reviews.AnyAsync(r => r.ArtisanProfileId == id && r.CustomerId == current.Id, ct))
            return Conflict(new { error = "You have already reviewed this artisan." });

        db.Reviews.Add(new Review
        {
            ArtisanProfileId = id,
            CustomerId = current.Id,
            Rating = dto.Rating,
            Comment = string.IsNullOrWhiteSpace(dto.Comment) ? null : dto.Comment.Trim(),
            CreatedAt = clock.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await RatingRecalculator.RecomputeAsync(db, id, ct);

        return Ok(new { message = "Thanks for your review." });
    }
}
