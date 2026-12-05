using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Identity.Domain;

namespace PuntoMed.Modules.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    internal const string Schema = "identity";

    public DbSet<Patient> Patients => Set<Patient>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        var users = builder.Entity<ApplicationUser>();
        users.Property(user => user.Email).IsRequired();
        users.Property(user => user.NormalizedEmail).IsRequired();
        users.HasIndex(user => user.NormalizedEmail).IsUnique();

        var patients = builder.Entity<Patient>();
        patients.ToTable("Patients");
        patients.HasKey(patient => patient.Id);
        patients.Property(patient => patient.Id).ValueGeneratedNever();
        patients.Property(patient => patient.DisplayName).IsRequired();
        patients.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<Patient>(patient => patient.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
