using PuntoMed.Modules.Scheduling.Domain;

namespace PuntoMed.Modules.Scheduling.Application;

public interface IWeeklyScheduleStore
{
    Task<IReadOnlyList<WorkingInterval>> GetAsync(Guid professionalId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WorkingInterval>> ReplaceAsync(Guid professionalId, IEnumerable<WorkingInterval> intervals, CancellationToken cancellationToken = default);
}
