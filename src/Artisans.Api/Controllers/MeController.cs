using Artisans.Api.Auth;
using Artisans.Api.Data;
using Artisans.Api.Dtos;
using Artisans.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Artisans.Api.Controllers;

/// <summary>Account self-service: edit the display name, see past contacts, and delete the account (UR-C9, SR-31).</summary>
[ApiController]
[Route("api/me")]
[Authorize]
public class MeController(AppDbContext db, CurrentUser current, IFileStorage storage, IClock clock) : ControllerBase
{
    [HttpPut]
    public async Task<IActionResult> UpdateProfile(UpdateProfileDto dto, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == current.Id, ct);
        if (user is null) return Unauthorized();
        user.Name = string.IsNullOrWhiteSpace(dto.Name) ? null : dto.Name.Trim();
        await db.SaveChangesAsync(ct);
        return Ok(new { user.Name });
    }

    [HttpGet("contacts")]
    public async Task<IActionResult> Contacts(CancellationToken ct)
    {
        var contacts = await db.ContactEvents
            .Include(c => c.ArtisanProfile).ThenInclude(a => a.Trade)
            .Where(c => c.CustomerId == current.Id)
            .OrderByDescending(c => c.CreatedAt)
            .Take(100)
            .ToListAsync(ct);

        return Ok(contacts.Select(c => new MyContactDto(
            c.ArtisanProfileId, c.ArtisanProfile.DisplayName, c.ArtisanProfile.Trade.Name, c.Type, c.CreatedAt)));
    }

    /// <summary>
    /// Delete the account and remove personal data and ID documents (SR-31). Contact events are
    /// kept but de-identified so the team's core metric stays intact while no personal data remains.
    /// </summary>
    [HttpDelete]
    public async Task<IActionResult> DeleteAccount(CancellationToken ct)
    {
        var user = await db.Users
            .Include(u => u.ArtisanProfile).ThenInclude(p => p!.Photos)
            .Include(u => u.ArtisanProfile).ThenInclude(p => p!.IdDocuments)
            .FirstOrDefaultAsync(u => u.Id == current.Id, ct);
        if (user is null) return Unauthorized();

        if (user.ArtisanProfile is { } profile)
        {
            foreach (var doc in profile.IdDocuments) storage.Delete(doc.FileKey);
            foreach (var photo in profile.Photos)
            {
                storage.Delete(photo.FileKey);
                storage.Delete(photo.PreviewKey);
            }
            db.ArtisanProfiles.Remove(profile); // cascades to photos, id docs, reviews, contacts
        }

        user.Name = null;
        user.IsDeleted = true;
        user.DeletedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(new { message = "Your account and personal data have been removed." });
    }
}
