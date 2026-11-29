using System.ComponentModel.DataAnnotations;
using Artisans.Api.Domain;

namespace Artisans.Api.Dtos;

public record UpsertArtisanProfileDto
{
    [Required, MaxLength(120)] public string DisplayName { get; init; } = default!;
    [Required] public Guid TradeId { get; init; }
    [Required] public Guid ServiceAreaId { get; init; }
    [MaxLength(1000)] public string? Bio { get; init; }
    [Range(0, 70)] public int YearsExperience { get; init; }
    [Required] public string WhatsAppNumber { get; init; } = default!;
    [Range(-90, 90)] public double Latitude { get; init; }
    [Range(-180, 180)] public double Longitude { get; init; }
}

public record SetAvailabilityDto
{
    public bool IsAvailable { get; init; }
}

public record PhotoDto(Guid Id, string Url, string PreviewUrl, int SortOrder);

public record ReviewDto(Guid Id, int Rating, string? Comment, DateTimeOffset CreatedAt, string? CustomerName);

/// <summary>A search result card: the public summary of an artisan plus the computed distance.</summary>
public record ArtisanCardDto(
    Guid Id,
    string DisplayName,
    string Trade,
    string ServiceArea,
    int YearsExperience,
    bool Verified,
    double AverageRating,
    int RatingCount,
    double? DistanceKm,
    string? PreviewUrl);

/// <summary>The full public profile (SR-5), including photos and recent reviews.</summary>
public record ArtisanDetailDto(
    Guid Id,
    string DisplayName,
    string Trade,
    string ServiceArea,
    string? Region,
    string? Bio,
    int YearsExperience,
    bool Verified,
    bool IsAvailable,
    double AverageRating,
    int RatingCount,
    double? DistanceKm,
    IReadOnlyList<PhotoDto> Photos,
    IReadOnlyList<ReviewDto> Reviews);

/// <summary>What an artisan sees about their own profile, including private status and metrics (UR-A5, UR-A8).</summary>
public record MyArtisanProfileDto(
    Guid Id,
    string DisplayName,
    string Trade,
    Guid TradeId,
    string ServiceArea,
    Guid ServiceAreaId,
    string? Bio,
    int YearsExperience,
    string WhatsAppNumber,
    double Latitude,
    double Longitude,
    VerificationStatus Status,
    string? RejectionReason,
    bool IsAvailable,
    double AverageRating,
    int RatingCount,
    int ProfileViewCount,
    int IdDocumentCount,
    IReadOnlyList<PhotoDto> Photos);

public record TradeDto(Guid Id, string Name, string Slug, bool Active);
public record ServiceAreaDto(Guid Id, string Name, string? Region, double Latitude, double Longitude, bool Active);
