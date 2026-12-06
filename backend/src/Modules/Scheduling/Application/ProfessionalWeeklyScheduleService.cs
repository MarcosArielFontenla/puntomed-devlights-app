using PuntoMed.Modules.Scheduling.Domain;

namespace PuntoMed.Modules.Scheduling.Application;

public interface IScheduleProfessionalLookup
{
    Task<ScheduleProfessional?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed record ScheduleProfessional(Guid ProfessionalId, bool IsActive);

public sealed class ProfessionalWeeklyScheduleService(
    IWeeklyScheduleStore store, IScheduleProfessionalLookup? ownership = null)
{
    public async Task<IReadOnlyList<WorkingInterval>?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var professionalId = await ResolveAsync(userId, cancellationToken);
        return professionalId is { } id ? await store.GetAsync(id, cancellationToken) : null;
    }

    public async Task<IReadOnlyList<WorkingInterval>?> ReplaceAsync(Guid userId, IReadOnlyList<WorkingInterval> intervals,
        CancellationToken cancellationToken)
    {
        var professionalId = await ResolveAsync(userId, cancellationToken);
        if (professionalId is not { } id)
        {
            return null;
        }

        try
        {
            WeeklySchedule.Create(id, intervals);
        }
        catch (ArgumentException error)
        {
            throw new InvalidWeeklyScheduleException(error);
        }

        return await store.ReplaceAsync(id, intervals, cancellationToken);
    }

    private async Task<Guid?> ResolveAsync(Guid userId, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        var lookup = ownership ?? throw new InvalidOperationException("The professional ownership lookup is not configured.");
        var match = await lookup.FindByUserIdAsync(userId, cancellationToken);
        if (match?.ProfessionalId == Guid.Empty)
        {
            throw new InvalidOperationException("The ownership lookup returned an invalid professional identifier.");
        }
        return match is { IsActive: true } ? match.ProfessionalId : null;
    }
}

public sealed class InvalidWeeklyScheduleException(ArgumentException innerException)
    : Exception("The weekly schedule failed domain validation.", innerException);
