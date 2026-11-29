using System.Security.Cryptography;
using Artisans.Api.Configuration;
using Artisans.Api.Data;
using Artisans.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Artisans.Api.Services;

public enum OtpRequestOutcome { Sent, TooSoon, InvalidPhone }
public enum OtpVerifyOutcome { Ok, NoChallenge, Expired, TooManyAttempts, WrongCode }

public readonly record struct OtpRequestResult(OtpRequestOutcome Outcome, string? DevCode = null);
public readonly record struct OtpVerifyResult(OtpVerifyOutcome Outcome, User? User = null, bool IsNewUser = false);

/// <summary>
/// Issues and checks phone one-time codes (SR-1, SR-2). Codes are random, stored only as a BCrypt
/// hash, expire after a TTL, are single-use, and are capped per attempt and per request rate.
/// </summary>
public class OtpService(
    AppDbContext db,
    IOtpSender sender,
    IClock clock,
    IOptions<OtpOptions> options)
{
    private readonly OtpOptions _opt = options.Value;

    public async Task<OtpRequestResult> RequestAsync(string rawPhone, UserRole role, CancellationToken ct = default)
    {
        var phone = PhoneNumbers.TryNormalize(rawPhone);
        if (phone is null) return new(OtpRequestOutcome.InvalidPhone);
        if (role == UserRole.Admin) role = UserRole.Customer; // admins are seeded, never self-registered

        var now = clock.UtcNow;
        var recent = await db.OtpChallenges
            .Where(c => c.Phone == phone)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (recent is not null && (now - recent.CreatedAt).TotalSeconds < _opt.RequestCooldownSeconds)
            return new(OtpRequestOutcome.TooSoon);

        // Invalidate older active challenges so only the newest code works, and cap the table per phone.
        var active = await db.OtpChallenges
            .Where(c => c.Phone == phone && c.ConsumedAt == null && c.ExpiresAt > now)
            .ToListAsync(ct);
        foreach (var c in active) c.ConsumedAt = now;

        var code = GenerateNumericCode(_opt.Length);
        db.OtpChallenges.Add(new OtpChallenge
        {
            Phone = phone,
            CodeHash = BCrypt.Net.BCrypt.HashPassword(code),
            IntendedRole = role,
            ExpiresAt = now.AddMinutes(_opt.TtlMinutes),
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        await sender.SendAsync(phone, code, ct);

        return new(OtpRequestOutcome.Sent, _opt.DevEchoCode ? code : null);
    }

    public async Task<OtpVerifyResult> VerifyAsync(string rawPhone, string code, CancellationToken ct = default)
    {
        var phone = PhoneNumbers.TryNormalize(rawPhone);
        if (phone is null) return new(OtpVerifyOutcome.NoChallenge);

        var now = clock.UtcNow;
        var challenge = await db.OtpChallenges
            .Where(c => c.Phone == phone && c.ConsumedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (challenge is null) return new(OtpVerifyOutcome.NoChallenge);
        if (now >= challenge.ExpiresAt) return new(OtpVerifyOutcome.Expired);
        if (challenge.Attempts >= _opt.MaxAttempts)
        {
            challenge.ConsumedAt = now;
            await db.SaveChangesAsync(ct);
            return new(OtpVerifyOutcome.TooManyAttempts);
        }

        if (!BCrypt.Net.BCrypt.Verify(code?.Trim(), challenge.CodeHash))
        {
            challenge.Attempts++;
            if (challenge.Attempts >= _opt.MaxAttempts)
            {
                challenge.ConsumedAt = now; // lock the challenge; a new code must be requested
                await db.SaveChangesAsync(ct);
                return new(OtpVerifyOutcome.TooManyAttempts);
            }
            await db.SaveChangesAsync(ct);
            return new(OtpVerifyOutcome.WrongCode);
        }

        challenge.ConsumedAt = now;

        var user = await db.Users.FirstOrDefaultAsync(u => u.Phone == phone, ct);
        var isNew = false;
        if (user is null)
        {
            user = new User
            {
                Phone = phone,
                Role = challenge.IntendedRole,
                ConsentAt = now,
                CreatedAt = now
            };
            db.Users.Add(user);
            isNew = true;
        }
        else if (user.IsDeleted)
        {
            // Reactivate a soft-deleted account on a fresh, verified sign-in.
            user.IsDeleted = false;
            user.DeletedAt = null;
        }

        await db.SaveChangesAsync(ct);
        return new(OtpVerifyOutcome.Ok, user, isNew);
    }

    private static string GenerateNumericCode(int length)
    {
        Span<char> chars = stackalloc char[length];
        for (var i = 0; i < length; i++)
            chars[i] = (char)('0' + RandomNumberGenerator.GetInt32(0, 10));
        return new string(chars);
    }
}
