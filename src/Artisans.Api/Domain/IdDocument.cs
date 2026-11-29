namespace Artisans.Api.Domain;

/// <summary>
/// A government ID submitted for verification (UR-A4). Stored in private storage that only
/// admins can read (SR-7); never served on a public route and deleted with the account (SR-31).
/// </summary>
public class IdDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ArtisanProfileId { get; set; }
    public ArtisanProfile ArtisanProfile { get; set; } = default!;

    /// <summary>Relative storage key inside the private uploads root.</summary>
    public string FileKey { get; set; } = default!;
    public string ContentType { get; set; } = default!;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
