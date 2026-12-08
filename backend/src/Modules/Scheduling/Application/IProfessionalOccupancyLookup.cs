namespace PuntoMed.Modules.Scheduling.Application;

public sealed record OccupiedTimeRange(DateTimeOffset StartsAt, DateTimeOffset EndsAt);

public interface IProfessionalOccupancyLookup
{
    Task<IReadOnlyList<OccupiedTimeRange>> GetOccupiedRangesAsync(
        Guid professionalId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);
}
