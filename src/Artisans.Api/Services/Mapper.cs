using Artisans.Api.Domain;
using Artisans.Api.Dtos;

namespace Artisans.Api.Services;

/// <summary>Pure entity-to-DTO mapping. <paramref name="mediaUrl"/> turns a storage key into a public URL.</summary>
public static class Mapper
{
    public static string PublicMediaUrl(string key) => "/media/" + key;

    public static string WhatsAppLink(string whatsAppNumber)
    {
        var digits = new string(whatsAppNumber.Where(char.IsDigit).ToArray());
        return $"https://wa.me/{digits}";
    }

    public static PhotoDto Photo(ProfilePhoto p) =>
        new(p.Id, PublicMediaUrl(p.FileKey), PublicMediaUrl(p.PreviewKey), p.SortOrder);

    public static ReviewDto Review(Review r) =>
        new(r.Id, r.Rating, r.Comment, r.CreatedAt, r.Customer?.Name);

    public static ArtisanCardDto Card(ArtisanProfile a, double? distanceKm)
    {
        var preview = a.Photos.OrderBy(p => p.SortOrder).FirstOrDefault();
        return new ArtisanCardDto(
            a.Id, a.DisplayName, a.Trade.Name, a.ServiceArea.Name, a.YearsExperience,
            a.Status == VerificationStatus.Approved, Math.Round(a.AverageRating, 2), a.RatingCount,
            distanceKm is null ? null : Math.Round(distanceKm.Value, 2),
            preview is null ? null : PublicMediaUrl(preview.PreviewKey));
    }

    public static ArtisanDetailDto Detail(ArtisanProfile a, double? distanceKm, IEnumerable<Review> reviews) =>
        new(
            a.Id, a.DisplayName, a.Trade.Name, a.ServiceArea.Name, a.ServiceArea.Region, a.Bio,
            a.YearsExperience, a.Status == VerificationStatus.Approved, a.IsAvailable,
            Math.Round(a.AverageRating, 2), a.RatingCount,
            distanceKm is null ? null : Math.Round(distanceKm.Value, 2),
            a.Photos.OrderBy(p => p.SortOrder).Select(Photo).ToList(),
            reviews.Select(Review).ToList());

    public static MyArtisanProfileDto Mine(ArtisanProfile a) =>
        new(
            a.Id, a.DisplayName, a.Trade.Name, a.TradeId, a.ServiceArea.Name, a.ServiceAreaId, a.Bio,
            a.YearsExperience, a.WhatsAppNumber, a.Latitude, a.Longitude, a.Status, a.RejectionReason,
            a.IsAvailable, Math.Round(a.AverageRating, 2), a.RatingCount, a.ProfileViewCount,
            a.IdDocuments.Count, a.Photos.OrderBy(p => p.SortOrder).Select(Photo).ToList());

    public static TradeDto Trade(Trade t) => new(t.Id, t.Name, t.Slug, t.Active);

    public static ServiceAreaDto Area(ServiceArea s) =>
        new(s.Id, s.Name, s.Region, s.Latitude, s.Longitude, s.Active);
}
