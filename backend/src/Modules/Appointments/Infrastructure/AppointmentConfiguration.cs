using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoMed.Modules.Appointments.Domain;

namespace PuntoMed.Modules.Appointments.Infrastructure;

internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("appointments", table =>
        {
            table.HasCheckConstraint("CK_appointments_time_range", """ "StartsAt" < "EndsAt" """);
            table.HasCheckConstraint("CK_appointments_status", """ "Status" IN (1, 2, 3, 4) """);
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.PatientId).IsRequired();
        builder.Property(a => a.ProfessionalId).IsRequired();
        builder.Property(a => a.StartsAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(a => a.EndsAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(a => a.Status).HasConversion<int>().IsRequired();
        builder.Property(a => a.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();

        builder.HasIndex(a => new { a.ProfessionalId, a.StartsAt, a.EndsAt });
    }
}
