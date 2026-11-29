namespace Artisans.Api.Domain;

/// <summary>
/// A one-time code sent to a phone (SR-1). The code itself is never stored in the clear — only a
/// BCrypt hash — and the challenge expires after a short TTL and a small number of attempts (SR-2).
/// </summary>
public class OtpChallenge
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Phone { get; set; } = default!;
    public string CodeHash { get; set; } = default!;

    /// <summary>Role the account will take if this is a first-time sign-up.</summary>
    public UserRole IntendedRole { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public bool IsActive(DateTimeOffset now) => ConsumedAt is null && now < ExpiresAt;
}
