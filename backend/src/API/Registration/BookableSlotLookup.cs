using PuntoMed.Modules.Appointments.Application;
using PuntoMed.Modules.Scheduling.Application;

namespace PuntoMed.API.Registration;

internal sealed class BookableSlotLookup(PublicAvailabilityService availability) : IBookableSlotLookup
{
    public async Task<DateTimeOffset?> FindEndAsync(Guid professionalId, DateTimeOffset startsAt,
        CancellationToken cancellationToken)
    {
        var result = await availability.GetAvailableSlotsAsync(professionalId,
            PublicAvailabilityService.MaxHorizonDays, cancellationToken);
        return result?.Days.SelectMany(day => day.Slots).FirstOrDefault(slot => slot.StartsAtUtc == startsAt)?.EndsAtUtc;
    }
}
