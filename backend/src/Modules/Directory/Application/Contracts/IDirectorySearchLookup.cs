namespace PuntoMed.Modules.Directory.Application.Contracts;

/// <summary>
/// Contrato público de Directory para el buscador de profesionales.
/// Professionals guarda solo IDs; para armar un resultado
/// necesita nombres y localidad, y los pide acá en lugar de consultar tablas ajenas.
/// Reutiliza los records de IProfessionalDirectoryLookup (CatalogItem, EstablishmentDetails).
/// </summary>
public interface IDirectorySearchLookup
{
    /// <summary>
    /// Devuelve solo los establecimientos ACTIVOS (con localidad activa) de la lista.
    /// Un ID inactivo o inexistente simplemente no aparece: quien llama usa esa ausencia
    /// para descartar a sus profesionales. Si <paramref name="localityId"/> viene informado,
    /// además se filtra por esa localidad.
    /// </summary>
    Task<IReadOnlyList<EstablishmentDetails>> FindActiveEstablishmentsAsync(
        IReadOnlyCollection<Guid> establishmentIds,
        Guid? localityId,
        CancellationToken cancellationToken);

    /// <summary>Devuelve solo las especialidades ACTIVAS de la lista.</summary>
    Task<IReadOnlyList<CatalogItem>> FindActiveSpecialtiesAsync(
        IReadOnlyCollection<Guid> specialtyIds,
        CancellationToken cancellationToken);

    /// <summary>Devuelve solo las coberturas ACTIVAS de la lista ordenadas por nombre.</summary>
    Task<IReadOnlyList<CatalogItem>> FindActiveCoveragesAsync(
        IReadOnlyCollection<Guid> coverageIds,
        CancellationToken cancellationToken);

    /// <summary>Indica si la cobertura existe y está activa en el catálogo.</summary>
    Task<bool> IsCoverageActiveAsync(
        Guid coverageId,
        CancellationToken cancellationToken);
}
