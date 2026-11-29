namespace Artisans.Api.Services;

/// <summary>Great-circle distance, used to sort artisans by how close they are (SR-13).</summary>
public static class GeoDistance
{
    private const double EarthRadiusKm = 6371.0088;

    /// <summary>Distance in kilometres between two WGS-84 points.</summary>
    public static double Km(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = ToRad(lat2 - lat1);
        var dLon = ToRad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2))
                * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusKm * c;
    }

    public static bool IsValidLat(double lat) => lat is >= -90 and <= 90;
    public static bool IsValidLon(double lon) => lon is >= -180 and <= 180;

    private static double ToRad(double deg) => deg * Math.PI / 180.0;
}
