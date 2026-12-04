using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MDMS.Infrastructure.Security;

public sealed class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly JwtOptions _options;

    public JwtTokenGenerator(IOptions<JwtOptions> options)
    {
        _options = options.Value;
    }

    public GeneratedTokenDto GenerateToken(User user)
    {
        if (string.IsNullOrWhiteSpace(_options.SecretKey) || Encoding.UTF8.GetByteCount(_options.SecretKey) < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SecretKey must be configured and at least 32 bytes long.");
        }

        var expiryMinutes = _options.ExpiryMinutes > 0 ? _options.ExpiryMinutes : JwtOptions.DefaultExpiryMinutes;
        var now = DateTimeOffset.UtcNow;
        var expiresAtUtc = now.AddMinutes(expiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("userCode", user.Code)
        };

        if (user.ZoneId.HasValue)
        {
            claims.Add(new Claim("zoneId", user.ZoneId.Value.ToString()));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAtUtc.UtcDateTime,
            signingCredentials: credentials);

        var encoded = new JwtSecurityTokenHandler().WriteToken(token);
        return new GeneratedTokenDto(encoded, expiresAtUtc);
    }
}
