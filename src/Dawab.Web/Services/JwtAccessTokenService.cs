using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Auth;
using Microsoft.IdentityModel.Tokens;

namespace Dawab.Web.Services;

public sealed class JwtAccessTokenService(IConfiguration configuration) : IAccessTokenService
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(60);
    private readonly string? _signingKey = configuration["Authentication:Jwt:SigningKey"];
    private readonly string _issuer = configuration["Authentication:Jwt:Issuer"] ?? "Dawab.Api";
    private readonly string _audience = configuration["Authentication:Jwt:Audience"] ?? "Dawab.Mobile";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_signingKey)
        && Encoding.UTF8.GetByteCount(_signingKey) >= 32;

    public IssuedAccessToken IssueToken(AuthResponseDto user)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("JWT signing key is not configured. Configure Authentication:Jwt:SigningKey with at least 32 UTF-8 bytes.");
        }

        var now = DateTime.UtcNow;
        var expiresAt = now.Add(TokenLifetime);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.MobilePhone, user.Phone),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("user_status", user.Status.ToString())
        };
        if (!string.IsNullOrWhiteSpace(user.ProfilePictureUrl))
        {
            claims.Add(new Claim("profile_picture", user.ProfilePictureUrl));
        }

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_signingKey!)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(_issuer, _audience, claims, now, expiresAt, credentials);
        return new IssuedAccessToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
