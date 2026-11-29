using Artisans.Api.Services;
using Xunit;

namespace Artisans.Tests;

public class PhoneNumbersTests
{
    [Theory]
    [InlineData("+233200000000", "+233200000000")]
    [InlineData("+233 20 000 0000", "+233200000000")]
    [InlineData("00233200000000", "+233200000000")]
    public void Normalizes_ValidNumbers(string input, string expected)
    {
        Assert.Equal(expected, PhoneNumbers.TryNormalize(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("12345")]
    [InlineData("+0123")]
    public void Rejects_InvalidNumbers(string input)
    {
        Assert.Null(PhoneNumbers.TryNormalize(input));
    }
}
