using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Appointments;

/// <summary>
/// Totales de turnos confirmados y cancelados por día. El día 2030-06-12 
/// va de 2030-06-12T03:00Z (inclusive) a 2030-06-13T03:00Z (exclusive).
/// </summary>
public sealed class ProfessionalAgendaTotalsTests
{
    private static readonly DateOnly Day = new(2030, 6, 12);
    private static readonly DateTimeOffset Midnight = new(2030, 6, 12, 3, 0, 0, TimeSpan.Zero);
    private static readonly Guid Mine = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static AppointmentsDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppointmentsDbContext>()
            .UseInMemoryDatabase($"agenda-totals-{Guid.NewGuid()}").Options);

    private static Appointment Entry(Guid professionalId, DateTimeOffset start, AppointmentStatus status) =>
        new(Guid.NewGuid(), Guid.NewGuid(), professionalId, start, start.AddMinutes(30), status, Midnight.AddDays(-3));

    [Fact]
    public async Task Totals_match_the_own_agenda_list_for_the_chosen_day()
    {
        await using var db = CreateDb();
        db.AddRange(
            Entry(Mine, Midnight, AppointmentStatus.Confirmed),
            Entry(Mine, Midnight.AddHours(5), AppointmentStatus.Confirmed),
            Entry(Mine, Midnight.AddHours(9), AppointmentStatus.Cancelled));
        await db.SaveChangesAsync();
        var agenda = new ProfessionalAgenda(db, TimeProvider.System);

        var totals = await agenda.TotalsForDayAsync(Mine, Day, default);
        var list = await agenda.ForDayAsync(Mine, Day, default);

        Assert.Equal(new AgendaTotals(2, 1), totals);
        // Coinciden con las reservas que muestra el listado del mismo día
        Assert.Equal(totals.Confirmed, list.Count(a => a.Status == "Confirmed"));
        Assert.Equal(totals.Cancelled, list.Count(a => a.Status == "Cancelled"));
    }

    [Fact]
    public async Task Day_without_appointments_returns_zeros()
    {
        await using var db = CreateDb();
        db.Add(Entry(Mine, Midnight.AddDays(3), AppointmentStatus.Confirmed)); // otro día
        await db.SaveChangesAsync();

        Assert.Equal(new AgendaTotals(0, 0), await new ProfessionalAgenda(db, TimeProvider.System).TotalsForDayAsync(Mine, Day, default));
    }

    [Fact]
    public async Task Only_the_argentine_day_counts_including_its_exact_boundaries()
    {
        await using var db = CreateDb();
        db.AddRange(
            Entry(Mine, Midnight, AppointmentStatus.Confirmed),                         // 00:00 ART: entra
            Entry(Mine, Midnight.AddHours(24).AddMinutes(-30), AppointmentStatus.Cancelled), // 23:30 ART: entra
            Entry(Mine, Midnight.AddMinutes(-30), AppointmentStatus.Confirmed),         // 23:30 ART del día anterior: no
            Entry(Mine, Midnight.AddHours(24), AppointmentStatus.Cancelled));           // 00:00 ART del día siguiente: no
        await db.SaveChangesAsync();

        Assert.Equal(new AgendaTotals(1, 1), await new ProfessionalAgenda(db, TimeProvider.System).TotalsForDayAsync(Mine, Day, default));
    }

    [Fact]
    public async Task Totals_never_include_appointments_of_another_professional()
    {
        await using var db = CreateDb();
        db.AddRange(
            Entry(Mine, Midnight, AppointmentStatus.Confirmed),
            Entry(Other, Midnight, AppointmentStatus.Confirmed),
            Entry(Other, Midnight.AddHours(1), AppointmentStatus.Confirmed),
            Entry(Other, Midnight.AddHours(2), AppointmentStatus.Cancelled));
        await db.SaveChangesAsync();
        var agenda = new ProfessionalAgenda(db, TimeProvider.System);

        Assert.Equal(new AgendaTotals(1, 0), await agenda.TotalsForDayAsync(Mine, Day, default));
        Assert.Equal(new AgendaTotals(2, 1), await agenda.TotalsForDayAsync(Other, Day, default));
        Assert.Equal(new AgendaTotals(0, 0), await agenda.TotalsForDayAsync(Guid.NewGuid(), Day, default));
    }

    [Fact]
    public async Task A_cancellation_moves_the_appointment_from_confirmed_to_cancelled()
    {
        await using var db = CreateDb();
        var entry = Entry(Mine, Midnight, AppointmentStatus.Confirmed);
        db.Add(entry);
        await db.SaveChangesAsync();
        var agenda = new ProfessionalAgenda(db, TimeProvider.System);
        Assert.Equal(new AgendaTotals(1, 0), await agenda.TotalsForDayAsync(Mine, Day, default));

        // El proveedor InMemory no soporta ExecuteUpdate: se cambia el estado con el change tracker
        db.Entry(entry).Property(a => a.Status).CurrentValue = AppointmentStatus.Cancelled;
        await db.SaveChangesAsync();

        Assert.Equal(new AgendaTotals(0, 1), await agenda.TotalsForDayAsync(Mine, Day, default));
    }
}
