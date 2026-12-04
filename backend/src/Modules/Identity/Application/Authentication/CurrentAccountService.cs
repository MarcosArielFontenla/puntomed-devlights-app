using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;

namespace PuntoMed.Modules.Identity.Application.Authentication;

public sealed class CurrentAccountService(IdentityDbContext context)
{
    public async Task<CurrentAccount?> GetAsync(Guid userId, string role, CancellationToken cancellationToken)
    {
        var account = await context.Users.AsNoTracking()
            .Where(user => user.Id == userId && user.IsActive)
            .Select(user => new
            {
                Roles = (from membership in context.UserRoles
                         join candidate in context.Roles on membership.RoleId equals candidate.Id
                         where membership.UserId == user.Id
                         orderby candidate.Id
                         select candidate.Name).Take(2).ToArray(),
                PatientId = role == IdentityRoles.Patient
                    ? context.Patients.Where(patient => patient.UserId == user.Id)
                        .Select(patient => (Guid?)patient.Id).FirstOrDefault()
                    : null,
            })
            .SingleOrDefaultAsync(cancellationToken);

        return account is { Roles.Length: 1 } && account.Roles[0] == role && IdentityRoles.IsSupported(role)
            ? new CurrentAccount(userId, role, account.PatientId)
            : null;
    }
}

public sealed record CurrentAccount(Guid UserId, string Role, Guid? PatientId);
