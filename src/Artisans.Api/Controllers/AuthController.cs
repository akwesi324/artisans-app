using Artisans.Api.Auth;
using Artisans.Api.Data;
using Artisans.Api.Domain;
using Artisans.Api.Dtos;
using Artisans.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Artisans.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    AppDbContext db,
    OtpService otp,
    JwtTokenService jwt,
    CurrentUser current) : ControllerBase
{
    /// <summary>Send a one-time code to a phone number (SR-1). In dev the code is echoed back.</summary>
    [HttpPost("request-otp")]
    public async Task<IActionResult> RequestOtp(RequestOtpDto dto, CancellationToken ct)
    {
        if (!dto.AcceptPrivacyPolicy)
            return BadRequest(Error("You must accept the privacy notice to continue."));

        var role = string.Equals(dto.Role, "artisan", StringComparison.OrdinalIgnoreCase)
            ? UserRole.Artisan
            : UserRole.Customer;

        var result = await otp.RequestAsync(dto.Phone, role, ct);
        return result.Outcome switch
        {
            OtpRequestOutcome.Sent => Ok(new { message = "Code sent.", devCode = result.DevCode }),
            OtpRequestOutcome.TooSoon => StatusCode(429, Error("Please wait a moment before requesting another code.")),
            OtpRequestOutcome.InvalidPhone => BadRequest(Error("Enter a valid phone number in international format, e.g. +233200000000.")),
            _ => BadRequest(Error("Could not send a code."))
        };
    }

    /// <summary>Verify a code and receive a session token. Creates the account on first verification.</summary>
    [HttpPost("verify-otp")]
    public async Task<IActionResult> VerifyOtp(VerifyOtpDto dto, CancellationToken ct)
    {
        var result = await otp.VerifyAsync(dto.Phone, dto.Code, ct);
        if (result.Outcome != OtpVerifyOutcome.Ok || result.User is null)
        {
            var message = result.Outcome switch
            {
                OtpVerifyOutcome.Expired => "That code has expired. Request a new one.",
                OtpVerifyOutcome.TooManyAttempts => "Too many attempts. Request a new code.",
                OtpVerifyOutcome.WrongCode => "That code is not correct.",
                _ => "No code was requested for this number."
            };
            return Unauthorized(Error(message));
        }

        var user = result.User;
        var hasProfile = await db.ArtisanProfiles.AnyAsync(p => p.UserId == user.Id, ct);
        var (token, expires) = jwt.Issue(user);
        return Ok(new AuthResultDto(token, expires, user.Id, user.Role, user.Phone, user.Name, result.IsNewUser, hasProfile));
    }

    /// <summary>The current session's identity.</summary>
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == current.Id, ct);
        if (user is null) return Unauthorized();
        var hasProfile = await db.ArtisanProfiles.AnyAsync(p => p.UserId == user.Id, ct);
        return Ok(new MeDto(user.Id, user.Role, user.Phone, user.Name, hasProfile));
    }

    private static object Error(string message) => new { error = message };
}
