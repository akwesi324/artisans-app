namespace Artisans.Api.Services;

/// <summary>Abstraction over the current time so OTP expiry and metrics windows are testable.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
