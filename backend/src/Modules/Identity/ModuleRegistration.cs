using Microsoft.Extensions.DependencyInjection;

namespace PuntoMed.Modules.Identity;

public static class ModuleRegistration
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services) => services;
}
