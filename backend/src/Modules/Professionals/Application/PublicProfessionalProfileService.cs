using PuntoMed.Modules.Directory.Application.Contracts;

namespace PuntoMed.Modules.Professionals.Application;

/// <summary>
/// Consulta la ficha pública de un profesional activo y publicado combinando los datos
/// del módulo Professionals con el catálogo provisto por Directory.
/// </summary>
public sealed class PublicProfessionalProfileService(
    IProfessionalStore professionalStore,
    IProfessionalDirectoryLookup directoryLookup)
{
    public async Task<PublicProfessionalProfileResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            return null;
        }

        var professional = await professionalStore.FindByIdAsync(id, cancellationToken);
        if (professional is not { IsActive: true, IsPublished: true })
        {
            return null;
        }

        var coverageIds = professional.Coverages
            .Select(coverage => coverage.CoverageId)
            .Distinct()
            .ToArray();

        var directoryData = await directoryLookup.FindAsync(
            professional.SpecialtyId,
            professional.EstablishmentId,
            coverageIds,
            cancellationToken);

        if (directoryData is null)
        {
            return null;
        }

        return new PublicProfessionalProfileResponse(
            professional.Id,
            professional.Name,
            professional.Contact,
            professional.RegistrationNumber,
            professional.Jurisdiction,
            professional.AcceptsPrivateCare,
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
                .Select(coverage => new ProfessionalCoverageResponse(coverage.Id, coverage.Name))
                .ToArray());
    }
}
