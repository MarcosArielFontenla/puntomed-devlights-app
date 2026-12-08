using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Appointments.Domain;

namespace PuntoMed.Modules.Appointments.Infrastructure;

public sealed class EfAppointmentOccupancyReader(AppointmentsDbContext db) : IAppointmentOccupancyReader
{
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
