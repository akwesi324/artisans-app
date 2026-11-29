using Artisans.Api.Configuration;
using Artisans.Api.Domain;
using Artisans.Api.Services;
using Artisans.Tests.Support;
using Microsoft.Extensions.Options;
using Xunit;

namespace Artisans.Tests;

public class OtpServiceTests
{
    private static OtpService Build(TestDb db, CapturingOtpSender sender, FakeClock clock, OtpOptions? opt = null) =>
        new(db.Context, sender, clock, Options.Create(opt ?? new OtpOptions
        {
            Length = 6, TtlMinutes = 10, MaxAttempts = 5, RequestCooldownSeconds = 30, DevEchoCode = true
        }));

    [Fact]
    public async Task Request_Then_Verify_CreatesUser_WithChosenRole()
    {
        using var db = new TestDb();
        var sender = new CapturingOtpSender();
        var clock = new FakeClock();
        var otp = Build(db, sender, clock);

        var req = await otp.RequestAsync("+233200000000", UserRole.Artisan);
        Assert.Equal(OtpRequestOutcome.Sent, req.Outcome);
        Assert.NotNull(sender.LastCode);

        var verify = await otp.VerifyAsync("+233200000000", sender.LastCode!);
        Assert.Equal(OtpVerifyOutcome.Ok, verify.Outcome);
        Assert.True(verify.IsNewUser);
        Assert.Equal(UserRole.Artisan, verify.User!.Role);
    }

    [Fact]
    public async Task Verify_WrongCode_Fails_AndCountsAttempt()
    {
        using var db = new TestDb();
        var sender = new CapturingOtpSender();
        var clock = new FakeClock();
        var otp = Build(db, sender, clock);
        await otp.RequestAsync("+233200000000", UserRole.Customer);

        var result = await otp.VerifyAsync("+233200000000", "000000");
        Assert.Equal(OtpVerifyOutcome.WrongCode, result.Outcome);
    }

    [Fact]
    public async Task Verify_AfterExpiry_Fails()
    {
        using var db = new TestDb();
        var sender = new CapturingOtpSender();
        var clock = new FakeClock();
        var otp = Build(db, sender, clock);
        await otp.RequestAsync("+233200000000", UserRole.Customer);

        clock.Advance(TimeSpan.FromMinutes(11));
        var result = await otp.VerifyAsync("+233200000000", sender.LastCode!);
        Assert.Equal(OtpVerifyOutcome.Expired, result.Outcome);
    }

    [Fact]
    public async Task Request_TwiceQuickly_IsRateLimited()
    {
        using var db = new TestDb();
        var sender = new CapturingOtpSender();
        var clock = new FakeClock();
        var otp = Build(db, sender, clock);

        await otp.RequestAsync("+233200000000", UserRole.Customer);
        var second = await otp.RequestAsync("+233200000000", UserRole.Customer);
        Assert.Equal(OtpRequestOutcome.TooSoon, second.Outcome);
    }

    [Fact]
    public async Task Verify_ExhaustingAttempts_LocksChallenge()
    {
        using var db = new TestDb();
        var sender = new CapturingOtpSender();
        var clock = new FakeClock();
        var otp = Build(db, sender, clock, new OtpOptions { MaxAttempts = 2, TtlMinutes = 10, Length = 6, DevEchoCode = true });
        await otp.RequestAsync("+233200000000", UserRole.Customer);

        Assert.Equal(OtpVerifyOutcome.WrongCode, (await otp.VerifyAsync("+233200000000", "111111")).Outcome);
        Assert.Equal(OtpVerifyOutcome.TooManyAttempts, (await otp.VerifyAsync("+233200000000", "222222")).Outcome);
        // Even the correct code no longer works once the challenge is locked.
        Assert.Equal(OtpVerifyOutcome.NoChallenge, (await otp.VerifyAsync("+233200000000", sender.LastCode!)).Outcome);
    }

    [Fact]
    public async Task Verify_ExistingUser_DoesNotDuplicate()
    {
        using var db = new TestDb();
        var sender = new CapturingOtpSender();
        var clock = new FakeClock();
        var otp = Build(db, sender, clock, new OtpOptions { RequestCooldownSeconds = 0, TtlMinutes = 10, Length = 6, MaxAttempts = 5, DevEchoCode = true });

        await otp.RequestAsync("+233200000000", UserRole.Customer);
        await otp.VerifyAsync("+233200000000", sender.LastCode!);
        await otp.RequestAsync("+233200000000", UserRole.Customer);
        var second = await otp.VerifyAsync("+233200000000", sender.LastCode!);

        Assert.Equal(OtpVerifyOutcome.Ok, second.Outcome);
        Assert.False(second.IsNewUser);
        Assert.Single(db.Context.Users);
    }
}
