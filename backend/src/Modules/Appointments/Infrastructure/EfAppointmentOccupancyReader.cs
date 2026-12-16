using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Appointments.Domain;

namespace PuntoMed.Modules.Appointments.Infrastructure;

public sealed class EfAppointmentOccupancyReader(AppointmentsDbContext db) : IAppointmentOccupancyReader
{
    public async Task<ILookup<Guid, OccupiedSlot>> GetBatchAsync(Guid[] ids, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var rows = await db.Appointments.AsNoTracking()
            .Where(a => ids.Contains(a.ProfessionalId) && a.Status != AppointmentStatus.Cancelled &&
                        a.StartsAt < to && a.EndsAt > from)
            .Select(a => new { a.ProfessionalId, a.StartsAt, a.EndsAt }).ToListAsync(ct);
        return rows.ToLookup(a => a.ProfessionalId, a => new OccupiedSlot(a.StartsAt, a.EndsAt));
    }

    public async Task<IReadOnlyList<OccupiedSlot>> GetOccupiedAsync(
        Guid professionalId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(professionalId, Guid.Empty);
        var normalizedFrom = fromUtc.ToUniversalTime();
        var normalizedTo = toUtc.ToUniversalTime();
        if (normalizedFrom >= normalizedTo)
        {
            return [];
        }

        return await db.Appointments
            .AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId &&
                        a.Status != AppointmentStatus.Cancelled &&
                        a.StartsAt < normalizedTo &&
                        a.EndsAt > normalizedFrom)
            .OrderBy(a => a.StartsAt)
            .Select(a => new OccupiedSlot(a.StartsAt, a.EndsAt))
            .ToListAsync(cancellationToken);
    }
}
