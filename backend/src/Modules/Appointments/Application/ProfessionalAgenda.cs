using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;

namespace PuntoMed.Modules.Appointments.Application;

public sealed record AgendaAppointment(Guid Id, Guid PatientId, DateTimeOffset StartsAtUtc, string Status);

/// <summary>
/// Cantidad de turnos confirmados y cancelados de una agenda en un día.
/// </summary>
public sealed record AgendaTotals(int Confirmed, int Cancelled);

public sealed class ProfessionalAgenda(AppointmentsDbContext db)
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
        return db.Appointments.AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId && a.StartsAt >= start && a.StartsAt < end)
            .OrderBy(a => a.StartsAt).ThenBy(a => a.Id)
            .Select(a => new AgendaAppointment(a.Id, a.PatientId, a.StartsAt,
                a.Status == AppointmentStatus.Cancelled ? "Cancelled" : "Confirmed")).ToListAsync(ct);
    }
}
