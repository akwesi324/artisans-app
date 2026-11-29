namespace Artisans.Api.Domain;

/// <summary>A compressed work photo (SR-6). Stored as a full image plus a small preview (NFR-2).</summary>
public class ProfilePhoto
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ArtisanProfileId { get; set; }
    public ArtisanProfile ArtisanProfile { get; set; } = default!;

    /// <summary>Relative storage key for the full image, served publicly.</summary>
    public string FileKey { get; set; } = default!;

    /// <summary>Relative storage key for the small preview image.</summary>
    public string PreviewKey { get; set; } = default!;

    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
