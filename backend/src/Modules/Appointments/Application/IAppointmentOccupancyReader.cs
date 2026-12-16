namespace PuntoMed.Modules.Appointments.Application;

public sealed record OccupiedSlot(DateTimeOffset StartsAt, DateTimeOffset EndsAt);

public interface IAppointmentOccupancyReader
{
    Task<ILookup<Guid, OccupiedSlot>> GetBatchAsync(Guid[] ids, DateTimeOffset from, DateTimeOffset to, CancellationToken ct);

    Task<IReadOnlyList<OccupiedSlot>> GetOccupiedAsync(
        Guid professionalId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);
}
