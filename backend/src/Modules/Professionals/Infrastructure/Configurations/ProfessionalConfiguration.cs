using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoMed.Modules.Professionals.Domain;

namespace PuntoMed.Modules.Professionals.Infrastructure.Configurations;

public class ProfessionalConfiguration : IEntityTypeConfiguration<Professional>
{
    public void Configure(EntityTypeBuilder<Professional> builder)
    {
        builder.ToTable("professionals");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.UserId).IsRequired();
        builder.HasIndex(x => x.UserId).IsUnique();
        builder.Property(x => x.SpecialtyId).IsRequired();
        builder.Property(x => x.EstablishmentId).IsRequired();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
        builder.Property(x => x.RegistrationNumber).HasMaxLength(30);
        builder.Property(x => x.Jurisdiction).HasMaxLength(80);
        builder.Property(x => x.Contact).IsRequired().HasMaxLength(150);
        builder.Property(x => x.AcceptsPrivateCare).IsRequired();
        builder.Property(x => x.IsPublished).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();

        builder.HasMany(x => x.Coverages)
            .WithOne()
            .HasForeignKey(x => x.ProfessionalId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProfessionalCoverageConfiguration : IEntityTypeConfiguration<ProfessionalCoverage>
{
    public void Configure(EntityTypeBuilder<ProfessionalCoverage> builder)
    {
        builder.ToTable("professional_coverages");
        builder.HasKey(x => new { x.ProfessionalId, x.CoverageId });

        builder.Property(x => x.ProfessionalId).IsRequired();
        builder.Property(x => x.CoverageId).IsRequired();
    }
}
