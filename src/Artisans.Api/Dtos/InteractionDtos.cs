using System.ComponentModel.DataAnnotations;
using Artisans.Api.Domain;

namespace Artisans.Api.Dtos;

public record ContactDto
{
    [Required] public ContactType Type { get; init; }
}

/// <summary>Returned after a contact is logged: the client uses these to open the dialler or WhatsApp (SR-17).</summary>
public record ContactResultDto(Guid ContactId, ContactType Type, string PhoneNumber, string? WhatsAppLink);

public record CreateReviewDto
{
    [Range(1, 5)] public int Rating { get; init; }
    [MaxLength(600)] public string? Comment { get; init; }
}

public record CreateReportDto
{
    [Required] public ReportTargetType TargetType { get; init; }
    [Required] public Guid TargetId { get; init; }
    [Required, MaxLength(600)] public string Reason { get; init; } = default!;
}

public record MyContactDto(Guid ArtisanProfileId, string ArtisanName, string Trade, ContactType Type, DateTimeOffset CreatedAt);
