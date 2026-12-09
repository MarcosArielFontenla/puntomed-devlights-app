using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Appointments.Domain;
using PuntoMed.Modules.Appointments.Infrastructure;

namespace PuntoMed.Modules.Appointments.Application;

public sealed record PatientAppointment(Guid Id, Guid ProfessionalId, DateTimeOffset StartsAtUtc, string Status);
public enum CancellationResult { Cancelled, Missing, AlreadyStarted }

public sealed class PatientAppointments(AppointmentsDbContext db, TimeProvider clock)
{
    public Task<List<PatientAppointment>> ListAsync(Guid patientId, CancellationToken ct) =>
        db.Appointments.AsNoTracking().Where(a => a.PatientId == patientId)
            .OrderByDescending(a => a.StartsAt).ThenBy(a => a.Id)
            .Select(a => new PatientAppointment(a.Id, a.ProfessionalId, a.StartsAt,
                a.Status == AppointmentStatus.Cancelled ? "Cancelled" : "Confirmed")).ToListAsync(ct);

    public async Task<CancellationResult> CancelAsync(Guid patientId, Guid id, CancellationToken ct)
    {
        var own = db.Appointments.Where(a => a.Id == id && a.PatientId == patientId);
        var now = clock.GetUtcNow();
        var changed = await own.Where(a => a.Status == AppointmentStatus.Confirmed && a.StartsAt > now)
            .ExecuteUpdateAsync(update => update.SetProperty(a => a.Status, AppointmentStatus.Cancelled), ct);
        if (changed == 1) return CancellationResult.Cancelled;

        var status = await own.Select(a => (AppointmentStatus?)a.Status).SingleOrDefaultAsync(ct);
        return status switch
        {
            null => CancellationResult.Missing,
            AppointmentStatus.Cancelled => CancellationResult.Cancelled,
            _ => CancellationResult.AlreadyStarted,
        };
    }
}
