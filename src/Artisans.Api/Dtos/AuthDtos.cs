using System.ComponentModel.DataAnnotations;
using Artisans.Api.Domain;

namespace Artisans.Api.Dtos;

public record RequestOtpDto
{
    [Required] public string Phone { get; init; } = default!;
    /// <summary>"customer" or "artisan"; defaults to customer. Ignored for existing accounts.</summary>
    public string? Role { get; init; }
    /// <summary>Must be true: the user accepts the privacy notice at sign-up (SR-32).</summary>
    public bool AcceptPrivacyPolicy { get; init; }
}

public record VerifyOtpDto
{
    [Required] public string Phone { get; init; } = default!;
    [Required] public string Code { get; init; } = default!;
}

public record AuthResultDto(
    string Token,
    DateTimeOffset ExpiresAt,
    Guid UserId,
    UserRole Role,
    string Phone,
    string? Name,
    bool IsNewUser,
    bool HasArtisanProfile);

public record MeDto(
    Guid UserId,
    UserRole Role,
    string Phone,
    string? Name,
    bool HasArtisanProfile);

public record UpdateProfileDto
{
    [MaxLength(120)] public string? Name { get; init; }
}
