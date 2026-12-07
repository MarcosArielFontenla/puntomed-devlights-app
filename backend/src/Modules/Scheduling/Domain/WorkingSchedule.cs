namespace PuntoMed.Modules.Scheduling.Domain;

public sealed class WorkingSchedule
{
    public Guid Id { get; private set; }
    public Guid ProfessionalId { get; private set; }
    public int DayOfWeek { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }

    internal WorkingSchedule(Guid id, Guid professionalId, int dayOfWeek, TimeOnly startTime, TimeOnly endTime)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(professionalId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(dayOfWeek, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dayOfWeek, 7);
        if (startTime.Ticks % TimeSpan.TicksPerMinute != 0 || endTime.Ticks % TimeSpan.TicksPerMinute != 0)
        {
            throw new ArgumentException("Working times must have minute precision.");
        }
        if (startTime >= endTime)
        {
            throw new ArgumentException("The working interval must end after it starts on the same day.", nameof(endTime));
        }

        Id = id;
        ProfessionalId = professionalId;
        DayOfWeek = dayOfWeek;
        StartTime = startTime;
        EndTime = endTime;
    }
}
