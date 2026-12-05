using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PuntoMed.Modules.Identity.Domain;

namespace PuntoMed.API.Authentication;

internal sealed record AccessTokenClaims(Guid UserId, string Role)
{
    private static readonly string[] Required = ["sub", "role", "iss", "aud", "iat", "exp", "jti"];

    internal static AccessTokenClaims? Read(JsonWebToken token, JwtSettings settings, DateTimeOffset now)
    {
        try
        {
            // Se inspecciona el JSON firmado después de autenticarlo, antes de confiar en los claims proyectados.
            using var document = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(token.EncodedPayload));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            var claims = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var member in document.RootElement.EnumerateObject())
            {
                if (Required.Contains(member.Name, StringComparer.Ordinal) && !claims.TryAdd(member.Name, member.Value))
                {
                    return null;
                }
            }
            if (claims.Count != Required.Length ||
                ReadString(claims["sub"]) is not { Length: 36 } subject ||
                !Guid.TryParseExact(subject, "D", out var userId) || userId == Guid.Empty ||
                ReadString(claims["role"]) is not { } role || !IdentityRoles.IsSupported(role) ||
                ReadString(claims["iss"]) != settings.Issuer || ReadString(claims["aud"]) != settings.Audience ||
                string.IsNullOrWhiteSpace(ReadString(claims["jti"])) ||
                !ReadDate(claims["iat"], out var issuedAt) || !ReadDate(claims["exp"], out var expiresAt) ||
                issuedAt < 0 || issuedAt > now.ToUnixTimeSeconds() + JwtSettings.ClockSkewSeconds ||
                expiresAt <= issuedAt || expiresAt - issuedAt > JwtSettings.LifetimeSeconds)
            {
                return null;
            }
            return new AccessTokenClaims(userId, role);
        }
        catch (Exception error) when (error is JsonException or FormatException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool ReadDate(JsonElement value, out long seconds)
    {
        seconds = 0;
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out seconds);
    }
}
