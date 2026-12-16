namespace PuntoMed.Modules.Professionals.Application;

public sealed record PublicProfessionalProfileResponse(
    Guid Id,
    string Name,
    string Contact,
    string? RegistrationNumber,
    string? Jurisdiction,
    bool AcceptsPrivateCare,
    ProfessionalSpecialtyResponse Specialty,
    ProfessionalEstablishmentResponse Establishment,
    IReadOnlyList<ProfessionalCoverageResponse> Coverages);

public sealed record ProfessionalSpecialtyResponse(Guid Id, string Name);

public sealed record ProfessionalEstablishmentResponse(
    Guid Id,
    string Name,
    string Address,
    string Contact,
    ProfessionalLocationResponse Location,
    string Province);

public sealed record ProfessionalLocationResponse(Guid Id, string Name);

public sealed record ProfessionalCoverageResponse(Guid Id, string Name);
