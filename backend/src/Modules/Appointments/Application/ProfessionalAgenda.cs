using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;

namespace PuntoMed.Modules.Appointments.Application;

public sealed record AgendaAppointment(Guid Id, Guid PatientId, DateTimeOffset StartsAtUtc, string Status);

public sealed class ProfessionalAgenda(AppointmentsDbContext db)
{
    private static readonly TimeZoneInfo Argentina = TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    public Task<List<AgendaAppointment>> ForDayAsync(Guid professionalId, DateOnly day, CancellationToken ct)
    {
        DateTimeOffset Midnight(DateOnly date) =>
            TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), Argentina);
        var start = Midnight(day);
        var end = Midnight(day.AddDays(1));
        return db.Appointments.AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId && a.StartsAt >= start && a.StartsAt < end)
            .OrderBy(a => a.StartsAt).ThenBy(a => a.Id)
            .Select(a => new AgendaAppointment(a.Id, a.PatientId, a.StartsAt,
                a.Status == AppointmentStatus.Cancelled ? "Cancelled" : "Confirmed")).ToListAsync(ct);
    }
}
