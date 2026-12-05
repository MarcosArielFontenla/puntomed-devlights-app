using System.Net.Mail;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;

namespace PuntoMed.Modules.Identity.Application.Authentication;

public sealed class AccountLoginService(IdentityDbContext context, UserManager<ApplicationUser> users,
    IPasswordHasher<ApplicationUser> hasher)
{
    private static readonly ApplicationUser DummyUser = new();
    private static readonly string DummyHash =
        new PasswordHasher<ApplicationUser>().HashPassword(DummyUser, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

    public async Task<LoginResult> LoginAsync(string? email, string? password, CancellationToken cancellationToken)
    {
        email = email?.Trim();
        if (email is null || email.Length > 256 || email.Any(char.IsControl) ||
            !MailAddress.TryCreate(email, out var address) || address.Address != email ||
            users.NormalizeEmail(email) is not { Length: <= 256 } normalizedEmail)
        {
            return new(LoginStatus.Invalid, Field: "email");
        }

        if (password is not { Length: >= 1 and <= 128 })
        {
            return new(LoginStatus.Invalid, Field: "password");
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // El bloqueo de fila serializa los cambios del contador de esta cuenta entre solicitudes concurrentes.
        var accounts = await context.Users
            .FromSqlInterpolated($"""SELECT * FROM identity."AspNetUsers" WHERE "NormalizedEmail" = {normalizedEmail} FOR UPDATE""")
            .ToListAsync(cancellationToken);
        var user = accounts.SingleOrDefault();
        if (user is null || !user.IsActive || await users.IsLockedOutAsync(user))
        {
            _ = hasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            return new(LoginStatus.Rejected);
        }

        if (!await users.CheckPasswordAsync(user, password))
        {
            if (await users.GetLockoutEnabledAsync(user))
            {
                EnsureSucceeded(await users.AccessFailedAsync(user));
                await transaction.CommitAsync(cancellationToken);
            }
            return new(LoginStatus.Rejected);
        }

        EnsureSucceeded(await users.ResetAccessFailedCountAsync(user));
        var roles = await users.GetRolesAsync(user);
        await transaction.CommitAsync(cancellationToken);
        return roles.Count == 1 && IdentityRoles.IsSupported(roles[0])
            ? new(LoginStatus.Authenticated, user.Id, roles[0])
            : new(LoginStatus.Rejected);
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("Identity failed to update the sign-in counter.");
        }
    }
}

public enum LoginStatus { Invalid, Rejected, Authenticated }

public sealed record LoginResult(LoginStatus Status, Guid UserId = default, string? Role = null, string? Field = null);
