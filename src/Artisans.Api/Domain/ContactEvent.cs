namespace Artisans.Api.Domain;

/// <summary>
/// A logged Call or WhatsApp tap (SR-18). This is the project's most important data: it is how
/// the team measures whether the app works, and it gates who may leave a review (SR-20).
/// </summary>
public class ContactEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CustomerId { get; set; }
    public User Customer { get; set; } = default!;

    public Guid ArtisanProfileId { get; set; }
    public ArtisanProfile ArtisanProfile { get; set; } = default!;

    public ContactType Type { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
