using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Domain;

namespace PuntoMed.Modules.Directory.Infrastructure;

/// <summary>
/// DbContext propio del módulo Directory. Ningún otro módulo debe usarlo.
/// </summary>
public class DirectoryDbContext : DbContext
{
    /// <summary>Schema exclusivo del módulo</summary>
    public const string Schema = "directory";

    public DirectoryDbContext(DbContextOptions<DirectoryDbContext> options) : base(options)
    {
    }

    public DbSet<Locality> Localities => Set<Locality>();
    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<Coverage> Coverages => Set<Coverage>();
    public DbSet<Establishment> Establishments => Set<Establishment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Todas las tablas del módulo viven en el schema "directory"
        modelBuilder.HasDefaultSchema(Schema);

        // Carga automáticamente todas las clases IEntityTypeConfiguration<T> del assembly
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DirectoryDbContext).Assembly);
    }
}
