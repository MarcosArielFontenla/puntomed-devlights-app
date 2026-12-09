using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Appointments.Infrastructure;

namespace PuntoMed.Modules.Appointments;

public static class ModuleRegistration
{
    public static IServiceCollection AddAppointmentsModule(this IServiceCollection services, string? connectionString = null)
    {
        services.AddScoped<ProfessionalAgenda>();
        services.AddDbContext<AppointmentsDbContext>(options =>
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Appointments requires ConnectionStrings:DefaultConnection.");
            }

            options.UseNpgsql(connectionString, postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", AppointmentsDbContext.Schema));
        });

        return services.AddScoped<IAppointmentOccupancyReader, EfAppointmentOccupancyReader>()
            .AddScoped<PatientAppointments>()
            .AddScoped<BookingService>();
    }
}
