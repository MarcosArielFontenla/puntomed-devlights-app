using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Scheduling.Domain;

namespace PuntoMed.Modules.Scheduling.Infrastructure;

public sealed class SchedulingDbContext(DbContextOptions<SchedulingDbContext> options) : DbContext(options)
{
    public const string Schema = "scheduling";
    internal DbSet<WorkingSchedule> WorkingSchedules => Set<WorkingSchedule>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SchedulingDbContext).Assembly);
    }
}

internal sealed class ScheduleOwner
{
    public Guid ProfessionalId { get; private set; }
}
