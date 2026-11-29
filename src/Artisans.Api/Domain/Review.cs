namespace Artisans.Api.Domain;

/// <summary>A 1-5 rating with an optional comment (SR-22). One per customer per artisan (SR-21).</summary>
public class Review
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CustomerId { get; set; }
    public User Customer { get; set; } = default!;

    public Guid ArtisanProfileId { get; set; }
    public ArtisanProfile ArtisanProfile { get; set; } = default!;

    public int Rating { get; set; }
    public string? Comment { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
