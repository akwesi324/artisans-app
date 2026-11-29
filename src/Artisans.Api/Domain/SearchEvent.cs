namespace Artisans.Api.Domain;

/// <summary>A lightweight record of a search, so admins can report search volume (SR-29).</summary>
public class SearchEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? CustomerId { get; set; }
    public string? TradeSlug { get; set; }
    public Guid? ServiceAreaId { get; set; }
    public int ResultCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
