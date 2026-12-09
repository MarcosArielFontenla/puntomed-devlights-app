using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Directory.Infrastructure;

namespace PuntoMed.Modules.Directory.Application;

internal sealed class ProfessionalReferenceNameLookup(DirectoryDbContext db) : IProfessionalReferenceNames
{
    public async Task<ProfessionalReferenceNames> GetAsync(Guid[] specialtyIds, Guid[] establishmentIds,
        CancellationToken cancellationToken)
    {
        // Administración necesita identificar también las referencias dadas de baja.
        var specialties = await db.Specialties.Where(item => specialtyIds.Contains(item.Id))
            .Select(item => new { item.Id, item.Name })
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var establishments = await db.Establishments.Where(item => establishmentIds.Contains(item.Id))
            .Select(item => new { item.Id, item.Name })
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        return new ProfessionalReferenceNames(specialties, establishments);
    }
}
