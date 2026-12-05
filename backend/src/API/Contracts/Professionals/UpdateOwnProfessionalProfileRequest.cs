namespace PuntoMed.API.Contracts.Professionals;

public sealed record UpdateOwnProfessionalProfileRequest(
    string Contact,
    Guid SpecialtyId,
    Guid EstablishmentId,
    bool AcceptsPrivateCare,
    IReadOnlyList<Guid>? CoverageIds);
