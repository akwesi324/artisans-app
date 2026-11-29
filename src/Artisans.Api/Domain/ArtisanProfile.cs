namespace Artisans.Api.Domain;

/// <summary>
/// The public-facing craftsperson profile (SR-5). One per artisan user. Only profiles that are
/// <see cref="VerificationStatus.Approved"/> and <see cref="IsAvailable"/> appear in search (SR-10).
/// </summary>
public class ArtisanProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }
    public User User { get; set; } = default!;

    public Guid TradeId { get; set; }
    public Trade Trade { get; set; } = default!;

    public Guid ServiceAreaId { get; set; }
    public ServiceArea ServiceArea { get; set; } = default!;

    public string DisplayName { get; set; } = default!;
    public string? Bio { get; set; }
    public int YearsExperience { get; set; }

    /// <summary>WhatsApp number in E.164; used to build the wa.me link (SR-17).</summary>
    public string WhatsAppNumber { get; set; } = default!;

    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public VerificationStatus Status { get; set; } = VerificationStatus.Unverified;
    public string? RejectionReason { get; set; }

    /// <summary>Artisan toggles this between available and unavailable (UR-A6).</summary>
    public bool IsAvailable { get; set; } = true;

    // Denormalised rating cache, recomputed on review changes (SR-23).
    public double AverageRating { get; set; }
    public int RatingCount { get; set; }

    public int ProfileViewCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ProfilePhoto> Photos { get; set; } = new List<ProfilePhoto>();
    public ICollection<IdDocument> IdDocuments { get; set; } = new List<IdDocument>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
    public ICollection<ContactEvent> ContactEvents { get; set; } = new List<ContactEvent>();
}
