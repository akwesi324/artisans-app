using Artisans.Api.Services;
using Xunit;

namespace Artisans.Tests;

public class GeoDistanceTests
{
    [Fact]
    public void SamePoint_IsZero()
    {
        Assert.Equal(0, GeoDistance.Km(5.556, -0.182, 5.556, -0.182), 3);
    }

    [Fact]
    public void KnownDistance_AccraToKumasi_IsAboutRight()
    {
        // Accra (5.6037, -0.1870) to Kumasi (6.6885, -1.6244): ~199 km great-circle.
        var km = GeoDistance.Km(5.6037, -0.1870, 6.6885, -1.6244);
        Assert.InRange(km, 195, 205);
    }

    [Fact]
    public void ShortDistance_WithinTown_IsSmall()
    {
        // ~1.1 km north-south step.
        var km = GeoDistance.Km(5.5560, -0.1820, 5.5660, -0.1820);
        Assert.InRange(km, 1.0, 1.3);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(90, 180, true)]
    [InlineData(91, 0, false)]
    [InlineData(0, 181, false)]
    public void Validation(double lat, double lon, bool valid)
    {
        Assert.Equal(valid, GeoDistance.IsValidLat(lat) && GeoDistance.IsValidLon(lon));
    }
}
