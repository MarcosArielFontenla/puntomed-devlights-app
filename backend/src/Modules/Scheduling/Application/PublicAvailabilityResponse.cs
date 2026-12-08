namespace PuntoMed.Modules.Scheduling.Application;

public sealed record AvailableSlot(
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string LocalStartTime,
    string LocalEndTime);

public sealed record AvailableDay(
    DateOnly Date,
    IReadOnlyList<AvailableSlot> Slots);

public sealed record PublicAvailabilityResponse(
    Guid ProfessionalId,
    string TimeZone,
    IReadOnlyList<AvailableDay> Days);
