namespace Artisans.Api.Services;

/// <summary>
/// Delivery channel for one-time codes. A real deployment implements this against an SMS gateway
/// (Hubtel, Twilio, ...). Development uses <see cref="ConsoleOtpSender"/> which just logs the code.
/// </summary>
public interface IOtpSender
{
    Task SendAsync(string phone, string code, CancellationToken ct = default);
}

public sealed class ConsoleOtpSender(ILogger<ConsoleOtpSender> logger) : IOtpSender
{
    public Task SendAsync(string phone, string code, CancellationToken ct = default)
    {
        logger.LogInformation("OTP for {Phone}: {Code}", phone, code);
        return Task.CompletedTask;
    }
}
