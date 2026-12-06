using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Domain;

namespace PuntoMed.Modules.Professionals.Infrastructure;

public sealed class EfProfessionalStore(ProfessionalsDbContext db) : IProfessionalStore
{
    public Task<Professional?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return db.Professionals
            .AsNoTracking()
            .Include(p => p.Coverages)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public Task<Professional?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return db.Professionals
            .AsNoTracking()
            .Include(p => p.Coverages)
            .SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);
    }

    public async Task UpdateOwnProfileAsync(
        Professional professional,
        IReadOnlyCollection<Guid> coverageIds,
        CancellationToken cancellationToken)
    {
        var tracked = await db.Professionals
            .Include(p => p.Coverages)
            .FirstOrDefaultAsync(p => p.Id == professional.Id, cancellationToken)
            ?? throw new InvalidOperationException($"Professional {professional.Id} was not found for update.");

        tracked.UpdateOwnProfile(
            professional.Contact,
            professional.SpecialtyId,
            professional.EstablishmentId,
            professional.AcceptsPrivateCare);

        tracked.Coverages.Clear();
        foreach (var coverageId in coverageIds.Distinct())
        {
            tracked.Coverages.Add(new ProfessionalCoverage(tracked.Id, coverageId));
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
