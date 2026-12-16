using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Professionals.Domain;

namespace PuntoMed.Modules.Professionals.Application;

public sealed record OwnProfessionalProfileResponse(
    Guid Id,
    string Name,
    string Contact,
    string? RegistrationNumber,
    string? Jurisdiction,
    bool AcceptsPrivateCare,
    bool IsPublished,
    ProfessionalSpecialtyResponse Specialty,
    ProfessionalEstablishmentResponse Establishment,
    IReadOnlyList<ProfessionalCoverageResponse> Coverages);

public sealed record UpdateOwnProfessionalProfileCommand(
    string Contact,
    Guid SpecialtyId,
    Guid EstablishmentId,
    bool AcceptsPrivateCare,
    IReadOnlyList<Guid> CoverageIds);

public enum UpdateOwnProfessionalProfileStatus
{
    Updated,
    NotFound,
    ValidationFailed
}

public sealed record UpdateOwnProfessionalProfileResult(
    UpdateOwnProfessionalProfileStatus Status,
    OwnProfessionalProfileResponse? Profile = null,
    IReadOnlyDictionary<string, string[]>? Errors = null);

/// <summary>
/// Consulta y actualización del perfil propio de un profesional autenticado.
/// </summary>
public sealed class OwnProfessionalProfileService(
    IProfessionalStore professionalStore,
    IProfessionalDirectoryLookup directoryLookup)
{
    public const int MaxContactLength = 150;

    public async Task<OwnProfessionalProfileResponse?> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            return null;
        }

        var professional = await professionalStore.FindByUserIdAsync(userId, cancellationToken);
        if (professional is not { IsActive: true })
        {
            return null;
        }

        var coverageIds = professional.Coverages
            .Select(c => c.CoverageId)
            .Distinct()
            .ToArray();

        var directoryData = await directoryLookup.FindAsync(
            professional.SpecialtyId,
            professional.EstablishmentId,
            coverageIds,
            cancellationToken);

        return directoryData is null ? null : MapResponse(professional, directoryData);
    }

    public async Task<UpdateOwnProfessionalProfileResult> UpdateByUserIdAsync(
        Guid userId,
        UpdateOwnProfessionalProfileCommand command,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            return new UpdateOwnProfessionalProfileResult(UpdateOwnProfessionalProfileStatus.NotFound);
        }

        var professional = await professionalStore.FindByUserIdAsync(userId, cancellationToken);
        if (professional is not { IsActive: true })
        {
            return new UpdateOwnProfessionalProfileResult(UpdateOwnProfessionalProfileStatus.NotFound);
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var trimmedContact = command.Contact?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedContact))
        {
            errors["contact"] = ["Ingresá un dato de contacto."];
        }
        else if (trimmedContact.Length > MaxContactLength)
        {
            errors["contact"] = [$"El contacto no puede superar los {MaxContactLength} caracteres."];
        }

        if (command.SpecialtyId == Guid.Empty)
        {
            errors["specialtyId"] = ["Seleccioná una especialidad válida."];
        }

        if (command.EstablishmentId == Guid.Empty)
        {
            errors["establishmentId"] = ["Seleccioná un establecimiento válido."];
        }

        var rawCoverages = command.CoverageIds ?? [];
        if (rawCoverages.Any(id => id == Guid.Empty))
        {
            errors["coverageIds"] = ["Las coberturas seleccionadas deben ser válidas."];
        }

        var distinctCoverages = rawCoverages
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (!command.AcceptsPrivateCare && distinctCoverages.Length == 0 && !errors.ContainsKey("coverageIds"))
        {
            errors["coverageIds"] = ["Seleccioná al menos una cobertura aceptada o habilitá atención particular."];
        }

        if (errors.Count > 0)
        {
            return new UpdateOwnProfessionalProfileResult(
                UpdateOwnProfessionalProfileStatus.ValidationFailed,
                Errors: errors);
        }

        var directoryData = await directoryLookup.FindAsync(
            command.SpecialtyId,
            command.EstablishmentId,
            distinctCoverages,
            cancellationToken);

        if (directoryData is null)
        {
            errors["directory"] = ["La especialidad o el establecimiento seleccionado no existe o no está activo."];
            return new UpdateOwnProfessionalProfileResult(
                UpdateOwnProfessionalProfileStatus.ValidationFailed,
                Errors: errors);
        }

        if (directoryData.Coverages.Count != distinctCoverages.Length)
        {
            errors["coverageIds"] = ["Una o más coberturas seleccionadas no existen o no están activas."];
            return new UpdateOwnProfessionalProfileResult(
                UpdateOwnProfessionalProfileStatus.ValidationFailed,
                Errors: errors);
        }

        professional.UpdateOwnProfile(
            trimmedContact,
            command.SpecialtyId,
            command.EstablishmentId,
            command.AcceptsPrivateCare);

        await professionalStore.UpdateOwnProfileAsync(professional, distinctCoverages, cancellationToken);

        return new UpdateOwnProfessionalProfileResult(
            UpdateOwnProfessionalProfileStatus.Updated,
            Profile: MapResponse(professional, directoryData));
    }

    private static OwnProfessionalProfileResponse MapResponse(
        Professional professional,
        ProfessionalDirectoryData directoryData)
    {
        return new OwnProfessionalProfileResponse(
            professional.Id,
            professional.Name,
            professional.Contact,
            professional.RegistrationNumber,
            professional.Jurisdiction,
            professional.AcceptsPrivateCare,
            professional.IsPublished,
            new ProfessionalSpecialtyResponse(directoryData.Specialty.Id, directoryData.Specialty.Name),
            new ProfessionalEstablishmentResponse(
                directoryData.Establishment.Id,
                directoryData.Establishment.Name,
                directoryData.Establishment.Address,
                directoryData.Establishment.Contact,
                new ProfessionalLocationResponse(
                    directoryData.Establishment.Location.Id,
                    directoryData.Establishment.Location.Name),
                directoryData.Establishment.Province),
            directoryData.Coverages
                .Select(c => new ProfessionalCoverageResponse(c.Id, c.Name))
                .ToArray());
    }
}
