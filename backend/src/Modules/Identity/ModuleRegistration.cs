using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;

namespace PuntoMed.Modules.Identity;

public static class ModuleRegistration
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services, string? connectionString) =>
        services.AddDbContext<IdentityDbContext>(options =>
            options.UseNpgsql(connectionString, postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema)));
}
