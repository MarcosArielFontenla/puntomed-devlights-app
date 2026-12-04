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
}
