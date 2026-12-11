using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;

namespace PuntoMed.Modules.Appointments.Application;

public sealed record AgendaAppointment(Guid Id, Guid PatientId, DateTimeOffset StartsAtUtc, string Status, bool CanRecordAttendance);
public enum AttendanceResult { Saved, Missing, Unavailable }

/// <summary>
/// Cantidad de turnos confirmados y cancelados de una agenda en un día.
/// </summary>
public sealed record AgendaTotals(int Confirmed, int Cancelled);

public sealed class ProfessionalAgenda(AppointmentsDbContext db, TimeProvider clock)
{
    private static readonly TimeZoneInfo Argentina = TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    // Ventana UTC [inicio, fin) del día. La comparten el listado y los totales para que
    // siempre cuenten exactamente los mismos turnos.
    private static (DateTimeOffset Start, DateTimeOffset End) DayRange(DateOnly day)
    {
        DateTimeOffset Midnight(DateOnly date) =>
            TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), Argentina);
        return (Midnight(day), Midnight(day.AddDays(1)));
    }

    /// <summary>
    /// Totales de confirmados y cancelados de la agenda de ese profesional en el día.
    /// Un día sin turnos devuelve ceros. El profesional lo resuelve el controller desde la cuenta
    /// autenticada: nunca llega por parámetro, así no se pueden consultar cifras de otra agenda.
    /// </summary>
    public async Task<AgendaTotals> TotalsForDayAsync(Guid professionalId, DateOnly day, CancellationToken ct)
    {
        var (start, end) = DayRange(day);
        var counts = await db.Appointments.AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId && a.StartsAt >= start && a.StartsAt < end)
            .GroupBy(a => a.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(ct);
        return new AgendaTotals(
            counts.Where(c => c.Status == AppointmentStatus.Confirmed).Sum(c => c.Count),
            counts.Where(c => c.Status == AppointmentStatus.Cancelled).Sum(c => c.Count));
    }

    public Task<List<AgendaAppointment>> ForDayAsync(Guid professionalId, DateOnly day, CancellationToken ct)
    {
        var (start, end) = DayRange(day);
        var now = clock.GetUtcNow();
        return db.Appointments.AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId && a.StartsAt >= start && a.StartsAt < end)
            .OrderBy(a => a.StartsAt).ThenBy(a => a.Id)
            .Select(a => new AgendaAppointment(a.Id, a.PatientId, a.StartsAt, a.Status.ToString(),
                a.Status == AppointmentStatus.Confirmed && a.EndsAt <= now))
            .ToListAsync(ct);
    }

    public async Task<AttendanceResult> RecordAttendanceAsync(Guid professionalId, Guid appointmentId,
        AppointmentStatus outcome, CancellationToken ct)
    {
        if (outcome is not (AppointmentStatus.Completed or AppointmentStatus.NoShow))
            throw new ArgumentOutOfRangeException(nameof(outcome));

        var own = db.Appointments.Where(a => a.Id == appointmentId && a.ProfessionalId == professionalId);
        var now = clock.GetUtcNow();
        var changed = await own.Where(a => a.Status == AppointmentStatus.Confirmed && a.EndsAt <= now)
            .ExecuteUpdateAsync(update => update.SetProperty(a => a.Status, outcome), ct);
        if (changed == 1) return AttendanceResult.Saved;

        var status = await own.Select(a => (AppointmentStatus?)a.Status).SingleOrDefaultAsync(ct);
        if (status == outcome) return AttendanceResult.Saved;
        return status is null ? AttendanceResult.Missing : AttendanceResult.Unavailable;
    }
}
