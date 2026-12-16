using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Scheduling.Application;

namespace PuntoMed.API.Registration;

internal sealed class ProfessionalOccupancyLookup(IAppointmentOccupancyReader occupancyReader)
    : IProfessionalOccupancyLookup, IBatchOccupancyLookup
{
    public async Task<ILookup<Guid, OccupiedTimeRange>> GetBatchAsync(Guid[] ids, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var slots = await occupancyReader.GetBatchAsync(ids, from, to, ct);
        return slots.SelectMany(group => group.Select(slot => (group.Key, slot)))
            .ToLookup(x => x.Key, x => new OccupiedTimeRange(x.slot.StartsAt, x.slot.EndsAt));
    }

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
