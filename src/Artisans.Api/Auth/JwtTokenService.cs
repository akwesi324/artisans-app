using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Artisans.Api.Configuration;
using Artisans.Api.Domain;
using Artisans.Api.Services;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Artisans.Api.Auth;

public class JwtTokenService(IOptions<JwtOptions> options, IClock clock)
{
    private readonly JwtOptions _opt = options.Value;

    public (string Token, DateTimeOffset ExpiresAt) Issue(User user)
    {
        var expires = clock.UtcNow.AddHours(_opt.AccessTokenHours);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("phone", user.Phone),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opt.Key));
        var token = new JwtSecurityToken(
            issuer: _opt.Issuer,
            audience: _opt.Audience,
            claims: claims,
            notBefore: clock.UtcNow.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
