using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Appointments.Domain;

namespace PuntoMed.Modules.Appointments.Infrastructure;

public sealed class AppointmentsDbContext(DbContextOptions<AppointmentsDbContext> options) : DbContext(options)
{
    public const string Schema = "appointments";

    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppointmentsDbContext).Assembly);
    }
}
