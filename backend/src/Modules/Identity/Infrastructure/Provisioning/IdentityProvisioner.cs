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
            throw new IdentityProvisioningException("Apply InitialIdentity before provisioning.");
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
                throw new IdentityProvisioningException($"An existing role name conflicts with {role}.");
            }
        }

        Guid? professionalUserId = null;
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
            if (assignedRoles.Count != 1 || assignedRoles[0] != role ||
                (demo?.Patient is not null && (!existing.IsActive ||
                    (role == IdentityRoles.Patient && !await context.Patients.AnyAsync(p => p.UserId == existing.Id)))))
            {
                throw new IdentityProvisioningException($"The account configured for {role} has incompatible roles.");
            }
            if (role == IdentityRoles.Professional) professionalUserId = existing.Id;
        }

        var createdRoles = new List<string>();
        foreach (var role in ManagedRoles)
        {
            if (existingRoles.Any(existing => existing.Name == role && existing.NormalizedName == roles.NormalizeKey(role)))
            {
                continue;
            }

            EnsureSucceeded(await roles.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.NewGuid() }),
                $"create the {role} role");
            createdRoles.Add(role);
        }

        foreach (var (role, account) in accountsToCreate)
        {
            var user = new ApplicationUser { Email = account.Email, UserName = account.Email };
            EnsureSucceeded(await users.CreateAsync(user, account.Password!), $"create the {role} demo account");
            EnsureSucceeded(await users.AddToRoleAsync(user, role), $"assign the {role} role");
            if (role == IdentityRoles.Professional) professionalUserId = user.Id;
            if (role == IdentityRoles.Patient)
            {
                context.Patients.Add(new Patient(user.Id, account.DisplayName!.Trim()));
                await context.SaveChangesAsync();
            }
        }

        await transaction.CommitAsync();
        return new IdentityProvisioningResult(createdRoles, accountsToCreate.Select(account => account.Role).ToArray(),
            accounts.Select(account => account.Role).Except(accountsToCreate.Select(account => account.Role)).ToArray(),
            existingRoles.Where(role => !ManagedRoles.Contains(role.Name, StringComparer.Ordinal))
                .Select(role => role.Name ?? "(unnamed)").ToArray())
            { ProfessionalUserId = demo?.Patient is not null ? professionalUserId : null };
    }

    private (string Role, DemoAccountOptions Account)[] ValidateDemo(IdentityProvisioningOptions demo)
    {
        var accounts = new List<(string Role, DemoAccountOptions Account)>();
        if (demo.Patient is { } patient)
        {
            if (patient.DisplayName?.Trim() is not { Length: >= 1 and <= 100 } name || name.Any(char.IsControl))
                throw new IdentityProvisioningException("The Patient display name is invalid.");
            accounts.Add((IdentityRoles.Patient, patient));
        }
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
            throw new IdentityProvisioningException("Configure at least one demo account in User Secrets.");
        }

        var emails = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (role, account) in accounts)
        {
            if (!MailAddress.TryCreate(account.Email, out var address) || address.Address != account.Email ||
                account.Email.Length > 256 || string.IsNullOrWhiteSpace(account.Password))
            {
                throw new IdentityProvisioningException($"The demo account configuration for {role} is incomplete or invalid.");
            }
            if (!emails.Add(users.NormalizeEmail(account.Email)!))
            {
                throw new IdentityProvisioningException("Demo account email addresses must be distinct.");
            }
        }

        return accounts.ToArray();
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var codes = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new IdentityProvisioningException($"Failed to {operation}. Error codes: {codes}.");
        }
    }
}

public sealed record IdentityProvisioningResult(
    IReadOnlyList<string> RolesCreated,
    IReadOnlyList<string> DemoAccountsCreated,
    IReadOnlyList<string> DemoAccountsPreserved,
    IReadOnlyList<string> UnmanagedRoles)
{
    public Guid? ProfessionalUserId { get; init; }
}

public sealed class IdentityProvisioningException(string message) : Exception(message);
