using Microsoft.AspNetCore.Identity;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;

namespace PuntoMed.Modules.Identity.Application.Registration;

public sealed class ProfessionalAccountService(UserManager<ApplicationUser> users)
{
    // The caller owns the transaction used by Identity's scoped EF store.
    public async Task<(Guid Id, IdentityResult Result)> CreateAsync(string email, string password)
    {
        var user = new ApplicationUser { Email = email, UserName = email };
        var creation = await users.CreateAsync(user, password);
        if (!creation.Succeeded) return (Guid.Empty, creation);
        var role = await users.AddToRoleAsync(user, IdentityRoles.Professional);
        if (!role.Succeeded) throw new InvalidOperationException("No se pudo asignar el rol Professional.");
        return (user.Id, creation);
    }
}
