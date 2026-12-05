using Microsoft.AspNetCore.Identity;

namespace PuntoMed.Modules.Identity.Infrastructure.Persistence;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser()
    {
        Id = Guid.NewGuid();
    }

    public bool IsActive { get; set; } = true;
}
