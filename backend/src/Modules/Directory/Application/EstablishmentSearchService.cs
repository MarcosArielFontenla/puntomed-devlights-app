using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Directory.Infrastructure;

namespace PuntoMed.Modules.Directory.Application;

/// <summary>
/// Búsqueda pública de establecimientos con filtros combinables (localidad y/o especialidad).
/// DirectoryService conserva su constructor actual y no depende de la oferta profesional.
/// </summary>
public sealed class EstablishmentSearchService(
    DirectoryDbContext db,
    IEstablishmentSpecialtyLookup specialtyLookup)
{
    /// <param name="localityId">solo establecimientos de esa localidad.</param>
    /// <param name="specialtyId">
    /// de esa especialidad (la especialidad se deriva de la oferta profesional).
    /// </param>
    public Task<IReadOnlyList<EstablishmentDto>> SearchAsync(
        Guid? localityId,
        Guid? specialtyId,
        CancellationToken cancellationToken = default)
        => SearchAsync(localityId, specialtyId, false, cancellationToken);

    /// <param name="onlyEmergency24h">
    /// solo los que DECLARAN guardia de 24 hs. Como la base ya es "activos", nunca aparece un
    /// establecimiento inactivo aunque tenga el indicador encendido.
    /// </param>
    public async Task<IReadOnlyList<EstablishmentDto>> SearchAsync(
        Guid? localityId,
        Guid? specialtyId,
        bool onlyEmergency24h,
        CancellationToken cancellationToken)
    {
        // solo establecimientos activos.
        var query = db.Establishments.AsNoTracking().Where(e => e.IsActive && e.Locality.IsActive);

        // Filtro por localidad: se resuelve en el schema "directory".
        if (localityId is not null)
        {
            query = query.Where(e => e.LocalityId == localityId);
        }

        // Filtro por guardia declarada: es un dato propio de Directory (no cruza módulos).
        if (onlyEmergency24h)
        {
            query = query.Where(e => e.HasEmergency24h);
        }

        // Filtro por especialidad: Directory no conoce a los profesionales. Pide los IDs
        // por el puerto y filtra SU PROPIA tabla con esa lista. Son dos consultas en dos
        // schemas distintos, combinadas por ID: no hay join entre schemas.
        if (specialtyId is not null)
        {
            var establishmentIds = (await specialtyLookup
                .GetEstablishmentIdsAsync(specialtyId.Value, cancellationToken)).ToList();

            //si nadie ofrece esa especialidad, el resultado es vacío sin ir a la base.
            if (establishmentIds.Count == 0)
            {
                return [];
            }

            query = query.Where(e => establishmentIds.Contains(e.Id));
        }

        // DTO para que el frontend pinte los resultados con la tarjeta existente.
        return await query
            .OrderBy(e => e.Name)
            .Select(DirectoryService.ToDto)
            .ToListAsync(cancellationToken);
    }
}
