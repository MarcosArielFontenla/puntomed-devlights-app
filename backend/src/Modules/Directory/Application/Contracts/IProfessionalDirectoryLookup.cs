namespace PuntoMed.Modules.Directory.Application.Contracts;

public interface IProfessionalDirectoryLookup
{
    Task<ProfessionalDirectoryData?> FindAsync(
        Guid specialtyId, Guid establishmentId,
        IReadOnlyCollection<Guid> coverageIds, CancellationToken cancellationToken);
}

public sealed record CatalogItem(Guid Id, string Name);
public sealed record EstablishmentDetails(
    Guid Id, string Name, string Address, string Contact, CatalogItem Location, string Province);
public sealed record ProfessionalDirectoryData(
    CatalogItem Specialty, EstablishmentDetails Establishment, IReadOnlyList<CatalogItem> Coverages);
