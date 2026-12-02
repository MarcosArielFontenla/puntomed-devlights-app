using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoMed.Modules.Identity;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Identity.Infrastructure.Provisioning;
using Xunit;

namespace PuntoMed.Tests;

public sealed class IdentityProvisioningTests
{
    internal const string ConnectionVariable = "PUNTOMED_IDENTITY_PROVISIONING_TEST_CONNECTION";

    [Fact]
    public async Task Password_policy_is_reusable_and_checks_length_without_composition_rules()
    {
        using var provider = new ServiceCollection().AddLogging().AddIdentityModule(null).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser();

        foreach (var (password, expected) in new[]
        {
            (new string('a', 14), false),
            (" una frase larga ", true),
            (new string('a', 128), true),
            (new string('a', 129), false),
        })
        {
            var results = await Task.WhenAll(manager.PasswordValidators
                .Select(validator => validator.ValidateAsync(manager, user, password)));
            Assert.Equal(expected, results.All(result => result.Succeeded));
        }
    }

    [Fact]
    public async Task Invalid_demo_configuration_is_rejected_before_opening_a_connection()
    {
        using var provider = new ServiceCollection().AddLogging().AddIdentityModule(null).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<IdentityProvisioner>();
        await Assert.ThrowsAsync<IdentityProvisioningException>(() =>
            provisioner.ProvisionAsync(new IdentityProvisioningOptions()));
        await Assert.ThrowsAsync<IdentityProvisioningException>(() =>
            provisioner.ProvisionAsync(new IdentityProvisioningOptions { Admin = new() { Email = "invalid" } }));
        await Assert.ThrowsAsync<IdentityProvisioningException>(() =>
            provisioner.ProvisionAsync(new IdentityProvisioningOptions
            {
                Admin = Account("same@example.test"),
                Professional = Account("SAME@example.test"),
            }));
    }

    [IsolatedIdentityPostgresFact]
    public async Task Provisioning_is_atomic_idempotent_and_preserves_existing_accounts()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable));
        Assert.Equal("127.0.0.1", connection.Host);
        Assert.NotEqual(55432, connection.Port);
        Assert.Equal("puntomed_identity_provisioning_test", connection.Database);

        await using var provider = new ServiceCollection().AddLogging()
            .AddIdentityModule(connection.ConnectionString).BuildServiceProvider();

        async Task<IdentityProvisioningResult> ProvisionAsync(IdentityProvisioningOptions? options)
        {
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IdentityProvisioner>().ProvisionAsync(options);
        }

        await using var inspection = provider.CreateAsyncScope();
        var context = inspection.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var users = inspection.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = inspection.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty(await context.Roles.ToListAsync());

        var professional = Account("professional@example.test");
        var admin = Account("admin@example.test");
        await Assert.ThrowsAsync<IdentityProvisioningException>(() => ProvisionAsync(new IdentityProvisioningOptions
        {
            Professional = professional,
            Admin = new DemoAccountOptions { Email = admin.Email, Password = "too short" },
        }));
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty(await context.Roles.ToListAsync());

        var roleResult = await ProvisionAsync(null);
        Assert.Equal(new[] { IdentityRoles.Patient, IdentityRoles.Professional, IdentityRoles.Admin }, roleResult.RolesCreated);
        var roleIds = await context.Roles.OrderBy(role => role.Name).Select(role => role.Id).ToArrayAsync();
        Assert.All(roleIds, id => Assert.NotEqual(Guid.Empty, id));
        Assert.False(await roles.RoleExistsAsync("Visitor"));
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty((await ProvisionAsync(null)).RolesCreated);
        Assert.Equal(roleIds, await context.Roles.OrderBy(role => role.Name).Select(role => role.Id).ToArrayAsync());

        Assert.True((await roles.CreateAsync(new IdentityRole<Guid>("Unmanaged") { Id = Guid.NewGuid() })).Succeeded);
        var result = await ProvisionAsync(new IdentityProvisioningOptions { Professional = professional, Admin = admin });
        Assert.Equal(new[] { "Unmanaged" }, result.UnmanagedRoles);
        Assert.Equal(new[] { IdentityRoles.Professional, IdentityRoles.Admin }, result.DemoAccountsCreated);

        var privileged = await users.FindByEmailAsync(admin.Email!);
        Assert.NotNull(privileged);
        var originalHash = privileged.PasswordHash;
        Assert.False(string.IsNullOrEmpty(originalHash));
        Assert.NotEqual(admin.Password, originalHash);
        Assert.True(await users.CheckPasswordAsync(privileged, admin.Password!));
        Assert.False(await users.CheckPasswordAsync(privileged, admin.Password!.Trim()));
        Assert.Equal(new[] { IdentityRoles.Admin }, await users.GetRolesAsync(privileged));
        var professionalUser = await users.FindByEmailAsync(professional.Email!);
        Assert.NotNull(professionalUser);
        Assert.Equal(new[] { IdentityRoles.Professional }, await users.GetRolesAsync(professionalUser));

        var repeated = await ProvisionAsync(new IdentityProvisioningOptions
        {
            Professional = professional,
            Admin = new DemoAccountOptions { Email = admin.Email, Password = "different valid password" },
        });
        Assert.Empty(repeated.DemoAccountsCreated);
        Assert.Equal(new[] { IdentityRoles.Professional, IdentityRoles.Admin }, repeated.DemoAccountsPreserved);
        var storedAdmin = await context.Users.AsNoTracking().SingleAsync(user => user.Email == admin.Email);
        Assert.Equal(privileged.Id, storedAdmin.Id);
        Assert.Equal(originalHash, storedAdmin.PasswordHash);

        var existing = Account("existing-patient@example.test");
        var patient = new ApplicationUser { Email = existing.Email, UserName = existing.Email };
        Assert.True((await users.CreateAsync(patient, existing.Password!)).Succeeded);
        Assert.True((await users.AddToRoleAsync(patient, IdentityRoles.Patient)).Succeeded);
        var patientHash = patient.PasswordHash;
        await Assert.ThrowsAsync<IdentityProvisioningException>(() => ProvisionAsync(new IdentityProvisioningOptions
        {
            Admin = existing,
            Professional = Account("another-professional@example.test"),
        }));
        Assert.Equal(new[] { IdentityRoles.Patient }, await users.GetRolesAsync(patient));
        Assert.Equal(patientHash, await context.Users.Where(user => user.Id == patient.Id)
            .Select(user => user.PasswordHash).SingleAsync());
        Assert.Equal(3, await context.Users.CountAsync());
        Assert.Equal(4, await context.Roles.CountAsync());
        Assert.Empty(await context.Patients.ToListAsync());

        var managedRole = await roles.FindByNameAsync(IdentityRoles.Admin);
        Assert.NotNull(managedRole);
        Assert.True((await roles.SetRoleNameAsync(managedRole, "ADMIN")).Succeeded);
        Assert.True((await roles.UpdateAsync(managedRole)).Succeeded);
        await Assert.ThrowsAsync<IdentityProvisioningException>(() => ProvisionAsync(null));
        Assert.Equal("ADMIN", await context.Roles.Where(role => role.Id == managedRole.Id)
            .Select(role => role.Name).SingleAsync());
    }

    private static DemoAccountOptions Account(string email) =>
        new() { Email = email, Password = $" {Guid.NewGuid():N} " };
}

internal sealed class IsolatedIdentityPostgresFactAttribute : FactAttribute
{
    public IsolatedIdentityPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(IdentityProvisioningTests.ConnectionVariable)))
        {
            Skip = "Requires an isolated local PostgreSQL database for provisioning tests.";
        }
    }
}
