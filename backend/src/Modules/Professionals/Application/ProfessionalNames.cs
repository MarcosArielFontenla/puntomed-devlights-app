using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Professionals.Infrastructure;

namespace PuntoMed.Modules.Professionals.Application;

public sealed class ProfessionalNames(ProfessionalsDbContext db)
{
    public Task<Dictionary<Guid, string>> GetAsync(Guid[] ids, CancellationToken ct) =>
        db.Professionals.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, ct);
}
