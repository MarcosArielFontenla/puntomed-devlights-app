using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PuntoMed.API.Contracts.Auth;

namespace PuntoMed.API.Authentication;

public sealed class AccessTokenIssuer
{
    private readonly JwtSettings _settings;
    private readonly TimeProvider _timeProvider;

    internal AccessTokenIssuer(JwtSettings settings, TimeProvider timeProvider)
    {
        _settings = settings;
        _timeProvider = timeProvider;
    }

    public LoginResponse Issue(Guid userId, string role)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(_timeProvider.GetUtcNow().ToUnixTimeSeconds());
        var expiry = now.AddSeconds(JwtSettings.LifetimeSeconds);
        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            IssuedAt = now.UtcDateTime,
            Expires = expiry.UtcDateTime,
            Subject = new ClaimsIdentity([
                new Claim("sub", userId.ToString("D")),
                new Claim("role", role),
                new Claim("jti", Guid.NewGuid().ToString("D")),
            ]),
            SigningCredentials = new SigningCredentials(_settings.Key, SecurityAlgorithms.HmacSha256),
        });
        return new LoginResponse(token, expiry);
    }
}
