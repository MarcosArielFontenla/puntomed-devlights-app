using Microsoft.Extensions.DependencyInjection;

namespace PuntoMed.Modules.Appointments;

public static class ModuleRegistration
{
    public static IServiceCollection AddAppointmentsModule(this IServiceCollection services) => services;
}
