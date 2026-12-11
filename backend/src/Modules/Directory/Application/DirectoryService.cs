using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Domain;
using PuntoMed.Modules.Directory.Infrastructure;

namespace PuntoMed.Modules.Directory.Application;

/// <summary>
/// Implementación que consulta directamente el DbContext del módulo
/// </summary>
public sealed class DirectoryService : IDirectoryService
{
    private readonly DirectoryDbContext _db;

    public DirectoryService(DirectoryDbContext db)
    {
        _db = db;
    }

    // Proyección entidad -> DTO reutilizada por listado, detalle y búsqueda.
    internal static readonly Expression<Func<Establishment, EstablishmentDto>> ToDto = e =>
        new EstablishmentDto(
            e.Id,
            e.Name,
            e.Address,
            e.LocalityId,
            e.Locality.Name,
            e.Locality.Province,
            e.Phone,
            e.Email,
            e.HasEmergency24h,
            e.Latitude,
            e.Longitude);

    public async Task<IReadOnlyList<LocalityDto>> GetLocalitiesAsync(CancellationToken ct = default)
    {
        return await _db.Localities
            .AsNoTracking()
            .Where(l => l.IsActive)
            .OrderBy(l => l.Name)
            .Select(l => new LocalityDto(l.Id, l.Name, l.Province))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CatalogItemDto>> GetSpecialtiesAsync(CancellationToken ct = default)
    {
        return await _db.Specialties
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new CatalogItemDto(s.Id, s.Name))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CatalogItemDto>> GetCoveragesAsync(CancellationToken ct = default)
    {
        return await _db.Coverages
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new CatalogItemDto(c.Id, c.Name))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<EstablishmentDto>> GetEstablishmentsAsync(CancellationToken ct = default)
    {
        return await _db.Establishments
            .AsNoTracking()
            .Where(e => e.IsActive && e.Locality.IsActive)
            .OrderBy(e => e.Name)                // se ordena ANTES de proyectar
            .Select(ToDto)
            .ToListAsync(ct);
    }

    public async Task<EstablishmentDto?> GetEstablishmentAsync(Guid id, CancellationToken ct = default)
    {
        // Un establecimiento inactivo se comporta como inexistente (null => 404)
        return await _db.Establishments
            .AsNoTracking()
            .Where(e => e.Id == id && e.IsActive && e.Locality.IsActive)
            .Select(ToDto)
            .FirstOrDefaultAsync(ct);
    }
}
