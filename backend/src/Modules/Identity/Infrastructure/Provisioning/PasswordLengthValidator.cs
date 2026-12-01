using Microsoft.AspNetCore.Identity;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;

namespace PuntoMed.Modules.Identity.Infrastructure.Provisioning;

internal sealed class PasswordLengthValidator : IPasswordValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user,
        string? password) => Task.FromResult(password is { Length: > 128 }
            ? IdentityResult.Failed(new IdentityError
            {
                Code = "PasswordTooLong",
                Description = "La contraseña admite hasta 128 caracteres.",
            })
            : IdentityResult.Success);
}
