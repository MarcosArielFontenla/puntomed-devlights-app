using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Scheduling.Application;

namespace PuntoMed.API.Registration;

internal sealed class ProfessionalOccupancyLookup(IAppointmentOccupancyReader occupancyReader)
    : IProfessionalOccupancyLookup
{
    public async Task<IReadOnlyList<OccupiedTimeRange>> GetOccupiedRangesAsync(
        Guid professionalId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        var occupied = await occupancyReader.GetOccupiedAsync(professionalId, fromUtc, toUtc, cancellationToken);
        return occupied.Select(slot => new OccupiedTimeRange(slot.StartsAt, slot.EndsAt)).ToArray();
    }
}
