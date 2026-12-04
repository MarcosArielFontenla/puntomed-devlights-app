namespace PuntoMed.API.Contracts.Auth;

public sealed class LoginResponse(string accessToken, DateTimeOffset expiresAtUtc)
{
    public string AccessToken { get; } = accessToken;
    public string TokenType => "Bearer";
    public DateTimeOffset ExpiresAtUtc { get; } = expiresAtUtc;
}
