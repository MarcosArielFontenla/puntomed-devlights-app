using PuntoMed.Modules.Scheduling.Domain;

namespace PuntoMed.Modules.Scheduling.Application;

public interface IWeeklyScheduleInitializer
{
    Task<bool> InitializeAsync(Guid professionalId, IEnumerable<WorkingInterval> intervals, CancellationToken ct);
}
