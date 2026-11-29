using Artisans.Api.Auth;
using Artisans.Api.Configuration;
using Artisans.Api.Data;
using Artisans.Api.Domain;
using Artisans.Api.Dtos;
using Artisans.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Artisans.Api.Controllers;

/// <summary>An artisan manages their own profile, work photos, ID document and availability.</summary>
[ApiController]
[Route("api/me/artisan")]
[Authorize(Roles = "Artisan")]
public class ArtisanProfileController(
    AppDbContext db,
    CurrentUser current,
    IFileStorage storage,
    ImageProcessor images,
    IClock clock,
    IOptions<UploadOptions> uploadOptions) : ControllerBase
{
    private const int MaxPhotos = 5;
    private readonly UploadOptions _uploads = uploadOptions.Value;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var profile = await LoadAsync(ct);
        return profile is null ? NotFound(new { error = "You have not created a profile yet." }) : Ok(Mapper.Mine(profile));
    }

    /// <summary>Create or update the profile (UR-A2). Editing details does not reset an existing approval.</summary>
    [HttpPut]
    public async Task<IActionResult> Upsert(UpsertArtisanProfileDto dto, CancellationToken ct)
    {
        var trade = await db.Trades.FirstOrDefaultAsync(t => t.Id == dto.TradeId && t.Active, ct);
        if (trade is null) return BadRequest(new { error = "Choose a valid trade." });
        var area = await db.ServiceAreas.FirstOrDefaultAsync(a => a.Id == dto.ServiceAreaId && a.Active, ct);
        if (area is null) return BadRequest(new { error = "Choose a valid service area." });
        if (PhoneNumbers.TryNormalize(dto.WhatsAppNumber) is not { } whatsApp)
            return BadRequest(new { error = "Enter a valid WhatsApp number in international format." });

        var profile = await db.ArtisanProfiles.FirstOrDefaultAsync(p => p.UserId == current.Id, ct);
        var creating = profile is null;
        profile ??= new ArtisanProfile { UserId = current.Id, Status = VerificationStatus.Unverified };

        profile.DisplayName = dto.DisplayName.Trim();
        profile.TradeId = dto.TradeId;
        profile.ServiceAreaId = dto.ServiceAreaId;
        profile.Bio = string.IsNullOrWhiteSpace(dto.Bio) ? null : dto.Bio.Trim();
        profile.YearsExperience = dto.YearsExperience;
        profile.WhatsAppNumber = whatsApp;
        profile.Latitude = dto.Latitude;
        profile.Longitude = dto.Longitude;
        profile.UpdatedAt = clock.UtcNow;

        if (creating) db.ArtisanProfiles.Add(profile);
        await db.SaveChangesAsync(ct);

        var saved = await LoadAsync(ct);
        return Ok(Mapper.Mine(saved!));
    }

    /// <summary>Toggle available/unavailable (UR-A6). Unavailable artisans drop out of search (SR-10).</summary>
    [HttpPut("availability")]
    public async Task<IActionResult> SetAvailability(SetAvailabilityDto dto, CancellationToken ct)
    {
        var profile = await db.ArtisanProfiles.FirstOrDefaultAsync(p => p.UserId == current.Id, ct);
        if (profile is null) return NotFound(new { error = "Create a profile first." });
        profile.IsAvailable = dto.IsAvailable;
        profile.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(new { profile.IsAvailable });
    }

    /// <summary>Upload a work photo (UR-A3). It is validated, compressed and given a small preview (SR-6).</summary>
    [HttpPost("photos")]
    [RequestSizeLimit(12_000_000)]
    public async Task<IActionResult> UploadPhoto(IFormFile file, CancellationToken ct)
    {
        var profile = await db.ArtisanProfiles.Include(p => p.Photos).FirstOrDefaultAsync(p => p.UserId == current.Id, ct);
        if (profile is null) return NotFound(new { error = "Create a profile first." });
        if (profile.Photos.Count >= MaxPhotos) return BadRequest(new { error = $"You can upload at most {MaxPhotos} photos." });
        if (file is null || file.Length == 0) return BadRequest(new { error = "No file was uploaded." });
        if (file.Length > _uploads.MaxImageBytes) return BadRequest(new { error = "That image is too large." });

        await using var stream = file.OpenReadStream();
        var processed = await images.TryProcessAsync(stream, ct);
        if (processed is not { } img) return BadRequest(new { error = "That file is not a supported image (use JPG or PNG)." });

        var fileKey = await storage.SavePublicAsync("photos", ".jpg", img.Full, ct);
        var previewKey = await storage.SavePublicAsync("previews", ".jpg", img.Preview, ct);
        var photo = new ProfilePhoto
        {
            ArtisanProfileId = profile.Id,
            FileKey = fileKey,
            PreviewKey = previewKey,
            SortOrder = profile.Photos.Count == 0 ? 0 : profile.Photos.Max(p => p.SortOrder) + 1,
            CreatedAt = clock.UtcNow
        };
        db.ProfilePhotos.Add(photo);
        await db.SaveChangesAsync(ct);
        return Ok(Mapper.Photo(photo));
    }

    [HttpDelete("photos/{photoId:guid}")]
    public async Task<IActionResult> DeletePhoto(Guid photoId, CancellationToken ct)
    {
        var profile = await db.ArtisanProfiles.FirstOrDefaultAsync(p => p.UserId == current.Id, ct);
        if (profile is null) return NotFound();
        var photo = await db.ProfilePhotos.FirstOrDefaultAsync(p => p.Id == photoId && p.ArtisanProfileId == profile.Id, ct);
        if (photo is null) return NotFound(new { error = "Photo not found." });

        storage.Delete(photo.FileKey);
        storage.Delete(photo.PreviewKey);
        db.ProfilePhotos.Remove(photo);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Submit an ID for verification (UR-A4). Stored privately (SR-7) and moves the profile into the
    /// pending queue (SR-8). The image itself is never returned on a public route.
    /// </summary>
    [HttpPost("id-document")]
    [RequestSizeLimit(12_000_000)]
    public async Task<IActionResult> UploadIdDocument(IFormFile file, CancellationToken ct)
    {
        var profile = await db.ArtisanProfiles.FirstOrDefaultAsync(p => p.UserId == current.Id, ct);
        if (profile is null) return NotFound(new { error = "Create a profile first." });
        if (file is null || file.Length == 0) return BadRequest(new { error = "No file was uploaded." });
        if (file.Length > _uploads.MaxImageBytes) return BadRequest(new { error = "That image is too large." });

        await using var stream = file.OpenReadStream();
        var processed = await images.TryProcessAsync(stream, ct);
        if (processed is not { } img) return BadRequest(new { error = "That file is not a supported image (use JPG or PNG)." });

        var key = await storage.SavePrivateAsync("ids", ".jpg", img.Full, ct);
        db.IdDocuments.Add(new IdDocument
        {
            ArtisanProfileId = profile.Id,
            FileKey = key,
            ContentType = "image/jpeg",
            CreatedAt = clock.UtcNow
        });

        // Submitting an ID moves an unverified or previously rejected profile back into the queue.
        if (profile.Status is VerificationStatus.Unverified or VerificationStatus.Rejected)
        {
            profile.Status = VerificationStatus.Pending;
            profile.RejectionReason = null;
        }
        profile.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(new { message = "ID submitted. Your profile is now pending review.", status = profile.Status.ToString() });
    }

    private Task<ArtisanProfile?> LoadAsync(CancellationToken ct) =>
        db.ArtisanProfiles
            .Include(p => p.Trade)
            .Include(p => p.ServiceArea)
            .Include(p => p.Photos)
            .Include(p => p.IdDocuments)
            .FirstOrDefaultAsync(p => p.UserId == current.Id, ct);
}
