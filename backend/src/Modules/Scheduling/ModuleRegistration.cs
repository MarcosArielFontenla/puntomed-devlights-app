using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Infrastructure;

namespace PuntoMed.Modules.Scheduling;

public static class ModuleRegistration
{
    public static IServiceCollection AddSchedulingModule(this IServiceCollection services, string? connectionString)
    {
        services.AddDbContext<SchedulingDbContext>(options =>
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Scheduling requires ConnectionStrings:DefaultConnection.");
            }

            options.UseNpgsql(connectionString, postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", SchedulingDbContext.Schema));
        });

        return services.AddScoped<IWeeklyScheduleStore, EfWeeklyScheduleStore>()
            .AddScoped<ProfessionalWeeklyScheduleService>();
    }
}
