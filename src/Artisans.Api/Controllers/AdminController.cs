using Artisans.Api.Auth;
using Artisans.Api.Data;
using Artisans.Api.Domain;
using Artisans.Api.Dtos;
using Artisans.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Artisans.Api.Controllers;

/// <summary>The admin surface: verification, moderation, reports, metrics and catalog (UR-D1..D6).</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController(AppDbContext db, CurrentUser current, IFileStorage storage, IClock clock) : ControllerBase
{
    // ----------------------------------------------------------------- verification queue (SR-27)
    [HttpGet("verifications")]
    public async Task<IActionResult> Verifications(CancellationToken ct)
    {
        var pending = await db.ArtisanProfiles
            .Include(a => a.User)
            .Include(a => a.Trade)
            .Include(a => a.ServiceArea)
            .Include(a => a.Photos)
            .Include(a => a.IdDocuments)
            .Where(a => a.Status == VerificationStatus.Pending)
            .OrderBy(a => a.UpdatedAt)
            .ToListAsync(ct);

        return Ok(pending.Select(a => new VerificationQueueItemDto(
            a.Id, a.DisplayName, a.User.Phone, a.Trade.Name, a.ServiceArea.Name, a.YearsExperience,
            a.UpdatedAt,
            a.IdDocuments.OrderBy(d => d.CreatedAt).Select(d => d.Id).ToList(),
            a.Photos.OrderBy(p => p.SortOrder).Select(Mapper.Photo).ToList())));
    }

    /// <summary>Stream a submitted ID document. Admin-only; this is the sole way to read one (SR-7).</summary>
    [HttpGet("id-documents/{docId:guid}")]
    public async Task<IActionResult> IdDocument(Guid docId, CancellationToken ct)
    {
        var doc = await db.IdDocuments.FirstOrDefaultAsync(d => d.Id == docId, ct);
        if (doc is null) return NotFound();
        var stream = storage.OpenPrivate(doc.FileKey);
        if (stream is null) return NotFound();
        return File(stream, doc.ContentType);
    }

    [HttpPost("artisans/{id:guid}/approve")]
    public Task<IActionResult> Approve(Guid id, CancellationToken ct) =>
        Transition(id, VerificationStatus.Approved, reason: null, "approve", ct);

    [HttpPost("artisans/{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, RejectDto dto, CancellationToken ct) =>
        Transition(id, VerificationStatus.Rejected, dto.Reason.Trim(), "reject", ct);

    [HttpPost("artisans/{id:guid}/suspend")]
    public Task<IActionResult> Suspend(Guid id, SuspendDto dto, CancellationToken ct) =>
        Transition(id, VerificationStatus.Suspended, dto.Reason?.Trim(), "suspend", ct);

    [HttpPost("artisans/{id:guid}/restore")]
    public Task<IActionResult> Restore(Guid id, CancellationToken ct) =>
        Transition(id, VerificationStatus.Approved, reason: null, "restore", ct);

    [HttpGet("artisans")]
    public async Task<IActionResult> Artisans([FromQuery] VerificationStatus? status, CancellationToken ct)
    {
        var q = db.ArtisanProfiles.Include(a => a.User).Include(a => a.Trade).AsQueryable();
        if (status is { } s) q = q.Where(a => a.Status == s);
        var rows = await q.OrderByDescending(a => a.UpdatedAt).Take(200).ToListAsync(ct);
        return Ok(rows.Select(a => new AdminArtisanRowDto(
            a.Id, a.DisplayName, a.User.Phone, a.Trade.Name, a.Status, a.IsAvailable,
            Math.Round(a.AverageRating, 2), a.RatingCount)));
    }

    // ----------------------------------------------------------------- reviews & reports (SR-28, SR-25)
    [HttpDelete("reviews/{id:guid}")]
    public async Task<IActionResult> DeleteReview(Guid id, CancellationToken ct)
    {
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (review is null) return NotFound();
        var artisanId = review.ArtisanProfileId;
        db.Reviews.Remove(review);
        await db.SaveChangesAsync(ct);
        await RatingRecalculator.RecomputeAsync(db, artisanId, ct);
        await AuditAsync("delete_review", "review", id, null, ct);
        return NoContent();
    }

    [HttpGet("reports")]
    public async Task<IActionResult> Reports([FromQuery] ReportStatus? status, CancellationToken ct)
    {
        var q = db.Reports.Include(r => r.Reporter).AsQueryable();
        if (status is { } s) q = q.Where(r => r.Status == s);
        var rows = await q.OrderByDescending(r => r.CreatedAt).Take(200).ToListAsync(ct);
        return Ok(rows.Select(r => new ReportRowDto(
            r.Id, r.TargetType, r.TargetId, r.Reason, r.Status, r.Reporter.Phone, r.CreatedAt)));
    }

    [HttpPost("reports/{id:guid}/resolve")]
    public async Task<IActionResult> ResolveReport(Guid id, CancellationToken ct)
    {
        var report = await db.Reports.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (report is null) return NotFound();
        report.Status = ReportStatus.Resolved;
        report.ResolvedAt = clock.UtcNow;
        report.ResolvedById = current.Id;
        await db.SaveChangesAsync(ct);
        await AuditAsync("resolve_report", "report", id, null, ct);
        return Ok(new { message = "Report resolved." });
    }

    // ----------------------------------------------------------------- metrics (SR-29)
    [HttpGet("metrics")]
    public async Task<IActionResult> Metrics([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, CancellationToken ct)
    {
        var toDate = to ?? clock.UtcNow;
        var fromDate = from ?? toDate.AddDays(-7);

        var signups = await db.Users.Where(u => u.CreatedAt >= fromDate && u.CreatedAt <= toDate).ToListAsync(ct);
        var metrics = new MetricsDto(
            fromDate, toDate,
            Signups: signups.Count,
            CustomerSignups: signups.Count(u => u.Role == UserRole.Customer),
            ArtisanSignups: signups.Count(u => u.Role == UserRole.Artisan),
            Searches: await db.SearchEvents.CountAsync(e => e.CreatedAt >= fromDate && e.CreatedAt <= toDate, ct),
            Contacts: await db.ContactEvents.CountAsync(e => e.CreatedAt >= fromDate && e.CreatedAt <= toDate, ct),
            Reviews: await db.Reviews.CountAsync(r => r.CreatedAt >= fromDate && r.CreatedAt <= toDate, ct),
            ApprovedArtisans: await db.ArtisanProfiles.CountAsync(a => a.Status == VerificationStatus.Approved, ct),
            PendingVerifications: await db.ArtisanProfiles.CountAsync(a => a.Status == VerificationStatus.Pending, ct),
            OpenReports: await db.Reports.CountAsync(r => r.Status == ReportStatus.Open, ct));
        return Ok(metrics);
    }

    // ----------------------------------------------------------------- catalog (SR-30)
    [HttpGet("trades")]
    public async Task<IActionResult> AllTrades(CancellationToken ct) =>
        Ok((await db.Trades.OrderBy(t => t.Name).ToListAsync(ct)).Select(Mapper.Trade));

    [HttpPost("trades")]
    public async Task<IActionResult> CreateTrade(CreateTradeDto dto, CancellationToken ct)
    {
        var slug = Slugify(string.IsNullOrWhiteSpace(dto.Slug) ? dto.Name : dto.Slug);
        if (await db.Trades.AnyAsync(t => t.Slug == slug, ct))
            return Conflict(new { error = "A trade with that slug already exists." });
        var trade = new Trade { Name = dto.Name.Trim(), Slug = slug, Active = dto.Active };
        db.Trades.Add(trade);
        await db.SaveChangesAsync(ct);
        await AuditAsync("create_trade", "trade", trade.Id, trade.Name, ct);
        return Ok(Mapper.Trade(trade));
    }

    [HttpPut("trades/{id:guid}")]
    public async Task<IActionResult> UpdateTrade(Guid id, CreateTradeDto dto, CancellationToken ct)
    {
        var trade = await db.Trades.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (trade is null) return NotFound();
        trade.Name = dto.Name.Trim();
        trade.Active = dto.Active;
        if (!string.IsNullOrWhiteSpace(dto.Slug)) trade.Slug = Slugify(dto.Slug);
        await db.SaveChangesAsync(ct);
        return Ok(Mapper.Trade(trade));
    }

    [HttpGet("areas")]
    public async Task<IActionResult> AllAreas(CancellationToken ct) =>
        Ok((await db.ServiceAreas.OrderBy(a => a.Name).ToListAsync(ct)).Select(Mapper.Area));

    [HttpPost("areas")]
    public async Task<IActionResult> CreateArea(CreateServiceAreaDto dto, CancellationToken ct)
    {
        var area = new ServiceArea
        {
            Name = dto.Name.Trim(),
            Region = string.IsNullOrWhiteSpace(dto.Region) ? null : dto.Region.Trim(),
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            Active = dto.Active
        };
        db.ServiceAreas.Add(area);
        await db.SaveChangesAsync(ct);
        await AuditAsync("create_area", "area", area.Id, area.Name, ct);
        return Ok(Mapper.Area(area));
    }

    [HttpPut("areas/{id:guid}")]
    public async Task<IActionResult> UpdateArea(Guid id, CreateServiceAreaDto dto, CancellationToken ct)
    {
        var area = await db.ServiceAreas.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (area is null) return NotFound();
        area.Name = dto.Name.Trim();
        area.Region = string.IsNullOrWhiteSpace(dto.Region) ? null : dto.Region.Trim();
        area.Latitude = dto.Latitude;
        area.Longitude = dto.Longitude;
        area.Active = dto.Active;
        await db.SaveChangesAsync(ct);
        return Ok(Mapper.Area(area));
    }

    // ----------------------------------------------------------------- helpers
    private async Task<IActionResult> Transition(Guid id, VerificationStatus status, string? reason, string action, CancellationToken ct)
    {
        if (status == VerificationStatus.Rejected && string.IsNullOrWhiteSpace(reason))
            return BadRequest(new { error = "A reason is required when rejecting." });

        var artisan = await db.ArtisanProfiles.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (artisan is null) return NotFound();

        artisan.Status = status;
        artisan.RejectionReason = status == VerificationStatus.Rejected ? reason : null;
        artisan.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await AuditAsync(action, "artisan", id, reason, ct);
        return Ok(new { id, status = status.ToString(), reason });
    }

    private async Task AuditAsync(string action, string targetType, Guid targetId, string? details, CancellationToken ct)
    {
        db.AuditLogs.Add(new AuditLog
        {
            AdminId = current.Id,
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            Details = details,
            CreatedAt = clock.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    private static string Slugify(string value)
    {
        var lower = value.Trim().ToLowerInvariant();
        var chars = lower.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        var slug = new string(chars);
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Trim('-');
    }
}
