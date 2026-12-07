using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoMed.Modules.Scheduling.Domain;

namespace PuntoMed.Modules.Scheduling.Infrastructure;

internal sealed class ScheduleOwnerConfiguration : IEntityTypeConfiguration<ScheduleOwner>
{
    public void Configure(EntityTypeBuilder<ScheduleOwner> builder)
    {
        builder.ToTable("schedule_owners", table =>
            table.HasCheckConstraint("CK_schedule_owners_professional_id", """
                "ProfessionalId" <> '00000000-0000-0000-0000-000000000000'::uuid
                """));
        builder.HasKey(owner => owner.ProfessionalId);
        builder.Property(owner => owner.ProfessionalId).ValueGeneratedNever();
    }
}

internal sealed class WorkingScheduleConfiguration : IEntityTypeConfiguration<WorkingSchedule>
{
    public void Configure(EntityTypeBuilder<WorkingSchedule> builder)
    {
        builder.ToTable("working_schedules", table =>
        {
            table.HasCheckConstraint("CK_working_schedules_weekday", """ "DayOfWeek" BETWEEN 1 AND 7 """);
            table.HasCheckConstraint("CK_working_schedules_time_range",
                """ "StartTime" < "EndTime" AND "EndTime" < TIME '24:00' """);
            table.HasCheckConstraint("CK_working_schedules_minute_precision",
                """ EXTRACT(SECOND FROM "StartTime") = 0 AND EXTRACT(SECOND FROM "EndTime") = 0 """);
        });
        builder.HasKey(interval => interval.Id);
        builder.Property(interval => interval.Id).ValueGeneratedNever();
        builder.Property(interval => interval.StartTime).HasColumnType("time without time zone");
        builder.Property(interval => interval.EndTime).HasColumnType("time without time zone");
        builder.HasOne<ScheduleOwner>().WithMany().HasForeignKey(interval => interval.ProfessionalId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(interval => new { interval.ProfessionalId, interval.DayOfWeek, interval.StartTime })
            .IsUnique();
    }
}
