using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoMed.Modules.Directory.Domain;

namespace PuntoMed.Modules.Directory.Infrastructure.Configurations;

// EF interpreta "false" como "sin valor" y aplicaría el default (true) al insertar,
// dejando activos registros que deberían estar inactivos.

public class LocalityConfiguration : IEntityTypeConfiguration<Locality>
{
    public void Configure(EntityTypeBuilder<Locality> builder)
    {
        builder.ToTable("localities");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Province).IsRequired().HasMaxLength(100);
        builder.Property(x => x.IsActive).IsRequired();

        // Impide duplicados aunque se cargue el seed varias veces
        builder.HasIndex(x => new { x.Name, x.Province }).IsUnique();
    }
}

public class SpecialtyConfiguration : IEntityTypeConfiguration<Specialty>
{
    public void Configure(EntityTypeBuilder<Specialty> builder)
    {
        builder.ToTable("specialties");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.IsActive).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();
    }
}

public class CoverageConfiguration : IEntityTypeConfiguration<Coverage>
{
    public void Configure(EntityTypeBuilder<Coverage> builder)
    {
        builder.ToTable("coverages");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.IsActive).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();
    }
}

public class EstablishmentConfiguration : IEntityTypeConfiguration<Establishment>
{
    public void Configure(EntityTypeBuilder<Establishment> builder)
    {
        builder.ToTable("establishments", table => table.HasCheckConstraint(
            "CK_establishments_coordinates",
            "(\"Latitude\" IS NULL AND \"Longitude\" IS NULL) OR " +
            "(\"Latitude\" IS NOT NULL AND \"Longitude\" IS NOT NULL AND " +
            "\"Latitude\" BETWEEN -90 AND 90 AND \"Longitude\" BETWEEN -180 AND 180)"));
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Address).IsRequired().HasMaxLength(250);
        builder.Property(x => x.Phone).IsRequired().HasMaxLength(40);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.HasEmergency24h).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();

        // Una localidad con establecimientos no se puede borrar por accidente
        builder.HasOne(x => x.Locality)
            .WithMany()
            .HasForeignKey(x => x.LocalityId)
            .OnDelete(DeleteBehavior.Restrict);

        // Para que el seed sea repetible sin duplicados
        builder.HasIndex(x => new { x.Name, x.LocalityId }).IsUnique();
    }
}
