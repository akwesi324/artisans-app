namespace Artisans.Api.Domain;

/// <summary>
/// A person with exactly one role (SR-3). Authentication is by phone number + one-time code,
/// so the phone number is the stable identity. Personal data here is deliberately minimal (NFR-5).
/// </summary>
public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>E.164 phone number, e.g. +233200000000. Unique across all users.</summary>
    public string Phone { get; set; } = default!;

    public UserRole Role { get; set; }

    public string? Name { get; set; }

    /// <summary>When the user accepted the privacy notice at sign-up (SR-32).</summary>
    public DateTimeOffset ConsentAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Soft-delete marker so contact history keeps referential meaning after account deletion (SR-31).</summary>
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    // Navigation
    public ArtisanProfile? ArtisanProfile { get; set; }
}
