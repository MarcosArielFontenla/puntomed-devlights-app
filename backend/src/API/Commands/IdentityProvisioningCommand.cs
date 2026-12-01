using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoMed.Modules.Identity.Infrastructure.Provisioning;

namespace PuntoMed.API.Commands;

internal static class IdentityProvisioningCommand
{
    internal const string Name = "provision-identity";

    internal static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        var includeDemo = args is [Name, "--demo"];
        if (args is not [Name] && !includeDemo)
        {
            Console.Error.WriteLine("Uso: provision-identity [--demo]");
            return 1;
        }
        if (!app.Environment.IsDevelopment() ||
            !IsPuntoMedLocal(app.Configuration.GetConnectionString("DefaultConnection")))
        {
            Console.Error.WriteLine("El aprovisionamiento requiere Development y PostgreSQL local de PuntoMed.");
            return 1;
        }

        try
        {
            IdentityProvisioningOptions? demo = null;
            if (includeDemo)
            {
                using var secrets = new ConfigurationManager();
                secrets.AddUserSecrets<Program>(optional: true);
                demo = secrets.GetSection("IdentityProvisioning:Demo").Get<IdentityProvisioningOptions>()
                    ?? new IdentityProvisioningOptions();
            }

            await using var scope = app.Services.CreateAsyncScope();
            var provisioner = scope.ServiceProvider.GetRequiredService<IdentityProvisioner>();
            var result = await provisioner.ProvisionAsync(demo);
            Console.WriteLine($"Roles creados: {JsonSerializer.Serialize(result.RolesCreated)}");
            Console.WriteLine($"Cuentas demo creadas: {JsonSerializer.Serialize(result.DemoAccountsCreated)}");
            Console.WriteLine($"Cuentas demo conservadas: {JsonSerializer.Serialize(result.DemoAccountsPreserved)}");
            Console.WriteLine($"Roles ajenos detectados: {JsonSerializer.Serialize(result.UnmanagedRoles)}");
            return 0;
        }
        catch (IdentityProvisioningException error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
        catch (Exception error) when (error is NpgsqlException or DbUpdateException or TimeoutException
            or InvalidOperationException or FormatException or System.IO.IOException)
        {
            Console.Error.WriteLine("No se pudo aprovisionar Identity. Revisá la configuración local y el estado de PostgreSQL antes de reintentar.");
            return 1;
        }
    }

    private static bool IsPuntoMedLocal(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return false;
        }

        try
        {
            var connection = new NpgsqlConnectionStringBuilder(connectionString);
            return connection.Host == "127.0.0.1" && connection.Port == 55432 &&
                connection.Database == "puntomed_dev" && connection.Username == "puntomed_dev";
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
