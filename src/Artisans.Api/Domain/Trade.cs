namespace Artisans.Api.Domain;

/// <summary>A trade category (plumber, electrician, ...). Admin-managed (SR-30).</summary>
public class Trade
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = default!;
    public string Slug { get; set; } = default!;
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ArtisanProfile> Artisans { get; set; } = new List<ArtisanProfile>();
}
