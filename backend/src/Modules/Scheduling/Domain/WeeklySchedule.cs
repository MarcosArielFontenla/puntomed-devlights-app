namespace PuntoMed.Modules.Scheduling.Domain;

public sealed record WorkingInterval(int DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

public static class WeeklySchedule
{
    public static IReadOnlyList<WorkingSchedule> Create(Guid professionalId, IEnumerable<WorkingInterval> intervals)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(professionalId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(intervals);

        var schedule = intervals.Select(interval => new WorkingSchedule(Guid.NewGuid(), professionalId,
                interval.DayOfWeek, interval.StartTime, interval.EndTime))
            .OrderBy(interval => interval.DayOfWeek)
            .ThenBy(interval => interval.StartTime)
            .ToList();

        for (var i = 1; i < schedule.Count; i++)
        {
            var previous = schedule[i - 1];
            var current = schedule[i];
            if (previous.DayOfWeek == current.DayOfWeek && previous.EndTime > current.StartTime)
            {
                throw new ArgumentException("Working intervals on the same weekday cannot overlap.", nameof(intervals));
            }
        }

        return schedule.AsReadOnly();
    }
}
