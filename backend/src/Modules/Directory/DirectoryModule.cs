using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Directory.Application;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Directory.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PuntoMed.Modules.Directory;

public static class DirectoryModule
{
    /// <summary>
    /// Registra el DbContext y los servicios del módulo.
    /// La API sigue arrancando sin base de datos. El error solo aparece si un endpoint
    /// del directorio se usa sin tener configurada la cadena de conexión.
    /// </summary>
    public static IServiceCollection AddDirectoryModule(
        this IServiceCollection services,
        string? connectionString)
    {
        services.AddScoped<AdminDirectoryService>();
        services.AddDbContext<DirectoryDbContext>(options =>
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Falta ConnectionStrings:DefaultConnection. " +
                    "Ejecutá node backend/scripts/start-dev-db.mjs o configurala en user-secrets.");
            }

            options.UseNpgsql(connectionString, npgsql =>
                // Historial de migraciones dentro del schema del módulo
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", DirectoryDbContext.Schema));
        });

        services.AddScoped<IDirectoryService, DirectoryService>();
        services.AddScoped<IProfessionalDirectoryLookup, ProfessionalDirectoryLookup>();
        services.AddScoped<IProfessionalReferenceNames, ProfessionalReferenceNameLookup>();

        // Búsqueda combinada de establecimientos y contrato público para el buscador de profesionales
        services.AddScoped<EstablishmentSearchService>();
        services.AddScoped<IDirectorySearchLookup, DirectorySearchLookup>();

        // Puerto por defecto ("nadie ofrece la especialidad"). TryAdd: si la API registra el
        // adaptador real (antes o después), ese es el que se usa.
        services.TryAddScoped<IEstablishmentSpecialtyLookup, NullEstablishmentSpecialtyLookup>();

        return services;
    }

    /// <summary>
    /// Ejecuta el seeder de datos demo. Se puede llamar varias veces.
    /// </summary>
    public static async Task SeedDirectoryDemoDataAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DirectoryDbContext>();
        await new DirectoryDemoDataSeeder(db).SeedAsync(ct);
    }
}
