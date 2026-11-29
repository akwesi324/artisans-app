namespace Artisans.Api.Domain;

/// <summary>
/// A named service area used as the manual-selection fallback when a customer denies
/// location permission (SR-13). Carries a centroid so distance sorting still works.
/// </summary>
public class ServiceArea
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = default!;
    public string? Region { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ArtisanProfile> Artisans { get; set; } = new List<ArtisanProfile>();
}
