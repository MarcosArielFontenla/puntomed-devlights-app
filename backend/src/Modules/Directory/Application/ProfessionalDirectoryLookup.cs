using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Directory.Infrastructure;

namespace PuntoMed.Modules.Directory.Application;

internal sealed class ProfessionalDirectoryLookup(DirectoryDbContext db) : IProfessionalDirectoryLookup
{
    public async Task<ProfessionalDirectoryData?> FindAsync(
        Guid specialtyId, Guid establishmentId,
        IReadOnlyCollection<Guid> coverageIds, CancellationToken cancellationToken)
    {
        var specialty = await db.Specialties.AsNoTracking()
            .Where(specialty => specialty.Id == specialtyId && specialty.IsActive)
            .Select(specialty => new CatalogItem(specialty.Id, specialty.Name))
            .SingleOrDefaultAsync(cancellationToken);
        if (specialty is null)
        {
            return null;
        }

        var establishment = await db.Establishments.AsNoTracking()
            .Where(establishment => establishment.Id == establishmentId &&
                establishment.IsActive && establishment.Locality.IsActive)
            .Select(establishment => new EstablishmentDetails(
                establishment.Id,
                establishment.Name,
                establishment.Address,
                establishment.Email == null ? establishment.Phone : establishment.Phone + " · " + establishment.Email,
                new CatalogItem(establishment.LocalityId, establishment.Locality.Name),
                establishment.Locality.Province))
            .SingleOrDefaultAsync(cancellationToken);
        if (establishment is null)
        {
            return null;
        }

        IReadOnlyList<CatalogItem> coverages = coverageIds.Count == 0
            ? []
            : await db.Coverages.AsNoTracking()
                .Where(coverage => coverage.IsActive && coverageIds.Contains(coverage.Id))
                .OrderBy(coverage => coverage.Name)
                .Select(coverage => new CatalogItem(coverage.Id, coverage.Name))
                .ToListAsync(cancellationToken);

        return new ProfessionalDirectoryData(specialty, establishment, coverages);
    }
}
