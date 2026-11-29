using System.ComponentModel.DataAnnotations;
using Artisans.Api.Domain;

namespace Artisans.Api.Dtos;

public record VerificationQueueItemDto(
    Guid ArtisanProfileId,
    string DisplayName,
    string Phone,
    string Trade,
    string ServiceArea,
    int YearsExperience,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<Guid> IdDocumentIds,
    IReadOnlyList<PhotoDto> Photos);

public record RejectDto
{
    [Required, MaxLength(500)] public string Reason { get; init; } = default!;
}

public record SuspendDto
{
    [MaxLength(500)] public string? Reason { get; init; }
}

public record AdminArtisanRowDto(
    Guid Id,
    string DisplayName,
    string Phone,
    string Trade,
    VerificationStatus Status,
    bool IsAvailable,
    double AverageRating,
    int RatingCount);

public record ReportRowDto(
    Guid Id,
    ReportTargetType TargetType,
    Guid TargetId,
    string Reason,
    ReportStatus Status,
    string ReporterPhone,
    DateTimeOffset CreatedAt);

public record MetricsDto(
    DateTimeOffset From,
    DateTimeOffset To,
    int Signups,
    int CustomerSignups,
    int ArtisanSignups,
    int Searches,
    int Contacts,
    int Reviews,
    int ApprovedArtisans,
    int PendingVerifications,
    int OpenReports);

public record CreateTradeDto
{
    [Required, MaxLength(60)] public string Name { get; init; } = default!;
    [MaxLength(60)] public string? Slug { get; init; }
    public bool Active { get; init; } = true;
}

public record CreateServiceAreaDto
{
    [Required, MaxLength(80)] public string Name { get; init; } = default!;
    [MaxLength(80)] public string? Region { get; init; }
    [Range(-90, 90)] public double Latitude { get; init; }
    [Range(-180, 180)] public double Longitude { get; init; }
    public bool Active { get; init; } = true;
}
