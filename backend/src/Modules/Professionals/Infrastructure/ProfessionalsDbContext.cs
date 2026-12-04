using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Professionals.Domain;

namespace PuntoMed.Modules.Professionals.Infrastructure;

/// <summary>
/// DbContext propio del módulo Professionals. Ningún otro módulo debe usarlo.
/// </summary>
public class ProfessionalsDbContext : DbContext
{
    /// <summary>Schema exclusivo del módulo</summary>
    public const string Schema = "professionals";

    public ProfessionalsDbContext(DbContextOptions<ProfessionalsDbContext> options) : base(options)
    {
    }

    public DbSet<Professional> Professionals => Set<Professional>();
    public DbSet<ProfessionalCoverage> ProfessionalCoverages => Set<ProfessionalCoverage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProfessionalsDbContext).Assembly);
    }
}
