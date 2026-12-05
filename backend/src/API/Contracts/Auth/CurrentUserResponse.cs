namespace PuntoMed.API.Contracts.Auth;

public sealed record CurrentUserResponse(Guid UserId, string Role, Guid? PatientId);
