using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;

namespace PuntoMed.Modules.Identity.Application.Registration;

public sealed class PatientNames(IdentityDbContext db)
{
    public Task<Dictionary<Guid, string>> GetAsync(Guid[] ids, CancellationToken ct) =>
        db.Patients.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
}
