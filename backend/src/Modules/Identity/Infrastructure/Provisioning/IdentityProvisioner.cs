using System.Data;
using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;

namespace PuntoMed.Modules.Identity.Infrastructure.Provisioning;

public sealed class IdentityProvisioner(
    IdentityDbContext context,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole<Guid>> roles)
{
    private const string InitialMigration = "20261201022254_InitialIdentity";
    private static readonly string[] ManagedRoles = [IdentityRoles.Patient, IdentityRoles.Professional, IdentityRoles.Admin];

    public async Task<IdentityProvisioningResult> ProvisionAsync(IdentityProvisioningOptions? demo)
    {
        (string Role, DemoAccountOptions Account)[] accounts = demo is null ? [] : ValidateDemo(demo);
        var appliedMigrations = await context.Database.GetAppliedMigrationsAsync();
        if (!appliedMigrations.Contains(InitialMigration, StringComparer.Ordinal))
        {
            throw new IdentityProvisioningException("InitialIdentity debe estar aplicada antes de aprovisionar.");
        }

        // Managers and stores resolve the same scoped context and participate in this transaction.
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var existingRoles = await roles.Roles.AsNoTracking().ToListAsync();
        foreach (var role in ManagedRoles)
        {
            var normalizedName = roles.NormalizeKey(role);
            if (existingRoles.Any(existing =>
                (existing.NormalizedName == normalizedName || roles.NormalizeKey(existing.Name) == normalizedName) &&
                (existing.Name != role || existing.NormalizedName != normalizedName)))
            {
                throw new IdentityProvisioningException($"Existe un nombre de rol incompatible con {role}.");
            }
        }

        var accountsToCreate = new List<(string Role, DemoAccountOptions Account)>();
        foreach (var (role, account) in accounts)
        {
            var existing = await users.FindByEmailAsync(account.Email!);
            if (existing is null)
            {
                accountsToCreate.Add((role, account));
                continue;
            }

            var assignedRoles = await users.GetRolesAsync(existing);
            if (assignedRoles.Count != 1 || assignedRoles[0] != role)
            {
                throw new IdentityProvisioningException($"La cuenta configurada para {role} tiene roles incompatibles.");
            }
        }

        var createdRoles = new List<string>();
        foreach (var role in ManagedRoles)
        {
            if (existingRoles.Any(existing => existing.Name == role && existing.NormalizedName == roles.NormalizeKey(role)))
            {
                continue;
            }

            EnsureSucceeded(await roles.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.NewGuid() }),
                $"crear el rol {role}");
            createdRoles.Add(role);
        }

        foreach (var (role, account) in accountsToCreate)
        {
            var user = new ApplicationUser { Email = account.Email, UserName = account.Email };
            EnsureSucceeded(await users.CreateAsync(user, account.Password!), $"crear la cuenta demo {role}");
            EnsureSucceeded(await users.AddToRoleAsync(user, role), $"asignar el rol {role}");
        }

        await transaction.CommitAsync();
        return new IdentityProvisioningResult(createdRoles, accountsToCreate.Select(account => account.Role).ToArray(),
            accounts.Select(account => account.Role).Except(accountsToCreate.Select(account => account.Role)).ToArray(),
            existingRoles.Where(role => !ManagedRoles.Contains(role.Name, StringComparer.Ordinal))
                .Select(role => role.Name ?? "(sin nombre)").ToArray());
    }

    private (string Role, DemoAccountOptions Account)[] ValidateDemo(IdentityProvisioningOptions demo)
    {
        var accounts = new List<(string Role, DemoAccountOptions Account)>();
        if (demo.Professional is not null)
        {
            accounts.Add((IdentityRoles.Professional, demo.Professional));
        }
        if (demo.Admin is not null)
        {
            accounts.Add((IdentityRoles.Admin, demo.Admin));
        }
        if (accounts.Count == 0)
        {
            throw new IdentityProvisioningException("Configurá al menos una cuenta demo en User Secrets.");
        }

        var emails = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (role, account) in accounts)
        {
            if (!MailAddress.TryCreate(account.Email, out var address) || address.Address != account.Email ||
                account.Email.Length > 256 || string.IsNullOrWhiteSpace(account.Password))
            {
                throw new IdentityProvisioningException($"Configuración demo incompleta o inválida para {role}.");
            }
            if (!emails.Add(users.NormalizeEmail(account.Email)!))
            {
                throw new IdentityProvisioningException("Los correos de las cuentas demo deben ser distintos.");
            }
        }

        return accounts.ToArray();
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var codes = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new IdentityProvisioningException($"No se pudo {operation}. Códigos: {codes}.");
        }
    }
}

public sealed record IdentityProvisioningResult(
    IReadOnlyList<string> RolesCreated,
    IReadOnlyList<string> DemoAccountsCreated,
    IReadOnlyList<string> DemoAccountsPreserved,
    IReadOnlyList<string> UnmanagedRoles);

public sealed class IdentityProvisioningException(string message) : Exception(message);
