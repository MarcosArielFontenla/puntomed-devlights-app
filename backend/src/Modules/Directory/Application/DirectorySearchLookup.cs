using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Directory.Infrastructure;

namespace PuntoMed.Modules.Directory.Application;

/// <summary>
/// Implementación interna de IDirectorySearchLookup. Es internal: otros módulos solo
/// ven la interfaz. Aplica las mismas reglas que ProfessionalDirectoryLookup
/// (establecimiento activo + localidad activa) para que un resultado de búsqueda
/// siempre pueda abrirse en la ficha pública del profesional.
/// </summary>
internal sealed class DirectorySearchLookup(DirectoryDbContext db) : IDirectorySearchLookup
{
    public async Task<IReadOnlyList<EstablishmentDetails>> FindActiveEstablishmentsAsync(
        IReadOnlyCollection<Guid> establishmentIds,
        Guid? localityId,
        CancellationToken cancellationToken)
    {
        // Sin IDs no hay nada que consultar.
        if (establishmentIds.Count == 0)
        {
            return [];
        }

        // List<Guid> para que EF Core lo traduzca a "Id = ANY(@ids)" en PostgreSQL.
        var ids = establishmentIds.ToList();

        var query = db.Establishments.AsNoTracking()
            .Where(e => e.IsActive && e.Locality.IsActive && ids.Contains(e.Id));

        if (localityId is not null)
        {
            query = query.Where(e => e.LocalityId == localityId);
        }

        return await query
            .Select(e => new EstablishmentDetails(
                e.Id,
                e.Name,
                e.Address,
                // Mismo formato de contacto que la ficha: "teléfono · email" si hay email
                e.Email == null ? e.Phone : e.Phone + " · " + e.Email,
                new CatalogItem(e.LocalityId, e.Locality.Name),
                e.Locality.Province))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CatalogItem>> FindActiveSpecialtiesAsync(
        IReadOnlyCollection<Guid> specialtyIds,
        CancellationToken cancellationToken)
    {
        if (specialtyIds.Count == 0)
        {
            return [];
        }

        var ids = specialtyIds.ToList();

        return await db.Specialties.AsNoTracking()
            .Where(s => s.IsActive && ids.Contains(s.Id))
            .Select(s => new CatalogItem(s.Id, s.Name))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CatalogItem>> FindActiveCoveragesAsync(
        IReadOnlyCollection<Guid> coverageIds,
        CancellationToken cancellationToken)
    {
        if (coverageIds.Count == 0)
        {
            return [];
        }

        var ids = coverageIds.ToList();

        return await db.Coverages.AsNoTracking()
            .Where(c => c.IsActive && ids.Contains(c.Id))
            .OrderBy(c => c.Name)
            .Select(c => new CatalogItem(c.Id, c.Name))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsCoverageActiveAsync(
        Guid coverageId,
        CancellationToken cancellationToken)
    {
        if (coverageId == Guid.Empty)
        {
            return false;
        }

        return await db.Coverages.AsNoTracking()
            .AnyAsync(c => c.Id == coverageId && c.IsActive, cancellationToken);
    }
}
