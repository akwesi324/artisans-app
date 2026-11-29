using Artisans.Api.Auth;
using Artisans.Api.Data;
using Artisans.Api.Domain;
using Artisans.Api.Dtos;
using Artisans.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Artisans.Api.Controllers;

/// <summary>Any signed-in user can report an artisan or a review (SR-25).</summary>
[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController(AppDbContext db, CurrentUser current, IClock clock) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateReportDto dto, CancellationToken ct)
    {
        var exists = dto.TargetType switch
        {
            ReportTargetType.Artisan => await db.ArtisanProfiles.AnyAsync(a => a.Id == dto.TargetId, ct),
            ReportTargetType.Review => await db.Reviews.AnyAsync(r => r.Id == dto.TargetId, ct),
            _ => false
        };
        if (!exists) return NotFound(new { error = "The item being reported was not found." });

        db.Reports.Add(new Report
        {
            ReporterId = current.Id,
            TargetType = dto.TargetType,
            TargetId = dto.TargetId,
            Reason = dto.Reason.Trim(),
            Status = ReportStatus.Open,
            CreatedAt = clock.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return Ok(new { message = "Thank you. Our team will review this." });
    }
}
