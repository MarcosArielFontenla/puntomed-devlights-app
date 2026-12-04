using System.Text.Json.Serialization;

namespace PuntoMed.API.Contracts.Auth;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class LoginRequest
{
    public string? Email { get; init; }
    public string? Password { get; init; }
}
