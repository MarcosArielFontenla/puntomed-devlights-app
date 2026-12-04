namespace PuntoMed.Modules.Directory.Application;

/// <summary>
/// Consultas públicas del directorio. Todas devuelven SOLO registros activos.
/// </summary>
public interface IDirectoryService
{
    Task<IReadOnlyList<LocalityDto>> GetLocalitiesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CatalogItemDto>> GetSpecialtiesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CatalogItemDto>> GetCoveragesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<EstablishmentDto>> GetEstablishmentsAsync(CancellationToken ct = default);

    /// <summary>Devuelve null si no existe o está inactivo (el controller responde 404).</summary>
    Task<EstablishmentDto?> GetEstablishmentAsync(Guid id, CancellationToken ct = default);
}
