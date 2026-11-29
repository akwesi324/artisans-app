using System.Text.RegularExpressions;

namespace Artisans.Api.Services;

/// <summary>Light E.164 normalisation. Not a full libphonenumber, but enough to keep one row per person.</summary>
public static partial class PhoneNumbers
{
    [GeneratedRegex(@"^\+[1-9]\d{6,14}$")]
    private static partial Regex E164();

    /// <summary>Returns a normalised +E164 number, or null if it cannot be made valid.</summary>
    public static string? TryNormalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var trimmed = raw.Trim();
        var cleaned = new string(trimmed.Where(c => char.IsDigit(c) || c == '+').ToArray());
        if (cleaned.StartsWith("00")) cleaned = "+" + cleaned[2..];
        if (!cleaned.StartsWith('+')) cleaned = "+" + cleaned;
        return E164().IsMatch(cleaned) ? cleaned : null;
    }

    public static bool IsValid(string? raw) => TryNormalize(raw) is not null;
}
