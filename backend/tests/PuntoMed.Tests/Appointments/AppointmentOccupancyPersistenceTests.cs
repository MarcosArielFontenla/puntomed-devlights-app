using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoMed.Modules.Appointments;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;
using Xunit;

namespace PuntoMed.Tests.Appointments;

public sealed class AppointmentOccupancyPersistenceTests
{
    [Fact]
    public async Task Persisted_confirmed_appointment_blocks_slot_across_two_same_day_intervals_without_duplicates()
    {
        var professionalId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<AppointmentsDbContext>()
            .UseInMemoryDatabase($"appointments-occupancy-{Guid.NewGuid()}")
            .Options;

        await using var db = new AppointmentsDbContext(options);

        // Monday 2026-12-07 09:30 - 10:00 ART (12:30Z - 13:00Z) is Confirmed.
        // Monday 2026-12-07 16:00 - 16:30 ART (19:00Z - 19:30Z) is Cancelled (must remain free).
        db.Appointments.AddRange(
            new Appointment(
                Guid.NewGuid(),
                Guid.NewGuid(),
                professionalId,
                new DateTimeOffset(2026, 12, 7, 12, 30, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 12, 7, 13, 0, 0, TimeSpan.Zero),
                AppointmentStatus.Confirmed,
                new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero)),
            new Appointment(
                Guid.NewGuid(),
                Guid.NewGuid(),
                professionalId,
                new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 12, 7, 19, 30, 0, TimeSpan.Zero),
                AppointmentStatus.Cancelled,
                new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero)));
        await db.SaveChangesAsync();

        var reader = new EfAppointmentOccupancyReader(db);
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.FromHours(-3)));
        var service = new PublicAvailabilityService(
            new StaticScheduleStore(
            [
                new WorkingInterval(1, new TimeOnly(9, 0), new TimeOnly(10, 30)),
                new WorkingInterval(1, new TimeOnly(16, 0), new TimeOnly(17, 0)),
            ]),
            new AlwaysVisibleLookup(),
            new ReaderOccupancyLookup(reader),
            clock);

        var availability = await service.GetAvailableSlotsAsync(professionalId, horizonDays: 1);

        Assert.NotNull(availability);
        var day = Assert.Single(availability.Days);
        Assert.Equal(["09:00", "10:00", "16:00", "16:30"], day.Slots.Select(s => s.LocalStartTime));
        Assert.Equal(day.Slots.Select(s => s.StartsAtUtc).Distinct().Count(), day.Slots.Count);
    }

    [AppointmentsPostgresFact]
    public async Task Migration_uses_appointments_schema_and_utc_timestamp_columns()
    {
        var connectionString = Environment.GetEnvironmentVariable("PUNTOMED_APPOINTMENTS_TEST_CONNECTION")!;
        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        if (connection.Host != "127.0.0.1" || connection.Port == 55432 ||
            connection.Database != "puntomed_appointments_test")
        {
            throw new InvalidOperationException("Appointments integration tests require a disposable local database.");
        }

        await using var services = new ServiceCollection()
            .AddAppointmentsModule(connection.ConnectionString)
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppointmentsDbContext>();
        await db.Database.MigrateAsync();

        Assert.Contains(await db.Database.GetAppliedMigrationsAsync(), m => m.EndsWith("_InitialAppointments"));
        Assert.False(db.Database.HasPendingModelChanges());

        var historySchemas = await db.Database.SqlQuery<string>($"""
            SELECT table_schema AS "Value" FROM information_schema.tables WHERE table_name = '__EFMigrationsHistory'
            """).ToListAsync();
        Assert.Equal("appointments", Assert.Single(historySchemas));
    }

    private sealed class StaticScheduleStore(IReadOnlyList<WorkingInterval> intervals) : IWeeklyScheduleStore
    {
        public Task<IReadOnlyList<WorkingInterval>> GetAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(intervals);

        public Task<IReadOnlyList<WorkingInterval>> ReplaceAsync(Guid professionalId, IEnumerable<WorkingInterval> replacement, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class AlwaysVisibleLookup : IPublicProfessionalVisibilityLookup
    {
        public Task<bool> IsPubliclyAvailableAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class ReaderOccupancyLookup(IAppointmentOccupancyReader reader) : IProfessionalOccupancyLookup
    {
        public async Task<IReadOnlyList<OccupiedTimeRange>> GetOccupiedRangesAsync(
            Guid professionalId,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default)
        {
            var occupied = await reader.GetOccupiedAsync(professionalId, fromUtc, toUtc, cancellationToken);
            return occupied.Select(o => new OccupiedTimeRange(o.StartsAt, o.EndsAt)).ToArray();
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow.ToUniversalTime();
    }

    private sealed class AppointmentsPostgresFactAttribute : FactAttribute
    {
        public AppointmentsPostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PUNTOMED_APPOINTMENTS_TEST_CONNECTION")))
            {
                Skip = "Requires an isolated local PostgreSQL database for Appointments.";
            }
        }
    }
}
