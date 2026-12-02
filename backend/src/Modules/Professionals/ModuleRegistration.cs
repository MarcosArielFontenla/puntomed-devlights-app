using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Infrastructure;

namespace PuntoMed.Modules.Professionals;

public static class ModuleRegistration
{
    public static IServiceCollection AddProfessionalsModule(this IServiceCollection services)
    {
        services.AddSingleton<IProfessionalStore>(_ => InMemoryProfessionalCatalog.CreateDefault());
        services.AddScoped<PublicProfessionalProfileService>();

        // Fallback temporal mientras Directory (#3) está pendiente; remover al integrar el servicio real.
        services.TryAddScoped<IProfessionalDirectoryLookup, FallbackProfessionalDirectoryLookup>();

        return services;
    }
}
