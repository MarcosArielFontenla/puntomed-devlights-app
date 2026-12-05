using Microsoft.IdentityModel.Tokens;

namespace PuntoMed.API.Authentication;

internal sealed class JwtSettings(string issuer, string audience, SymmetricSecurityKey key)
{
    internal const int LifetimeSeconds = 900;
    internal const int ClockSkewSeconds = 30;

    public string Issuer { get; } = issuer;
    public string Audience { get; } = audience;
    public SymmetricSecurityKey Key { get; } = key;

    internal static JwtSettings Read(IConfiguration configuration)
    {
        var issuer = configuration["Jwt:Issuer"];
        var audience = configuration["Jwt:Audience"];
        var signingKey = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) ||
            string.IsNullOrWhiteSpace(signingKey))
        {
            throw new InvalidOperationException("Jwt:Issuer, Jwt:Audience and Jwt:SigningKey are required for HTTP startup.");
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(signingKey);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be encoded in Base64.");
        }
        if (key.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 decoded bytes.");
        }
        return new JwtSettings(issuer, audience, new SymmetricSecurityKey(key));
    }
}
