using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Infrastructure;

namespace PuntoMed.Modules.Professionals;

public static class ModuleRegistration
{
    public static IServiceCollection AddProfessionalsModule(
        this IServiceCollection services,
        string? connectionString)
    {
        services.AddDbContext<ProfessionalsDbContext>(options =>
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Falta ConnectionStrings:DefaultConnection. " +
                    "Ejecutá node backend/scripts/start-dev-db.mjs o configurala en user-secrets.");
            }

            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", ProfessionalsDbContext.Schema));
        });

        services.AddScoped<IProfessionalStore, EfProfessionalStore>();
        services.AddScoped<ProfessionalNames>();
        services.AddScoped<PublicProfessionalSearch>();
        services.AddScoped<PublicProfessionalProfileService>();
        services.AddScoped<ProfessionalPublicationService>();
        services.AddScoped<OwnProfessionalProfileService>();
        services.AddScoped<ProfessionalsDemoDataSeeder>();

        return services;
    }

    /// <summary>
    /// Ejecuta el seeder de datos demo. Se puede llamar varias veces.
    /// </summary>
    public static async Task SeedProfessionalsDemoDataAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<ProfessionalsDemoDataSeeder>();
        await seeder.SeedAsync(ct);
    }
}
