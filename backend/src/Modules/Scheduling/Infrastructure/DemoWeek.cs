using PuntoMed.Modules.Scheduling.Domain;

namespace PuntoMed.Modules.Scheduling.Infrastructure;

public static class DemoWeek
{
    public static IEnumerable<WorkingInterval> ShowcaseHours() =>
        Enumerable.Range(1, 5).SelectMany(day => new[]
        {
            new WorkingInterval(day, new TimeOnly(9, 0), new TimeOnly(12, 0)),
            new WorkingInterval(day, new TimeOnly(15, 0), new TimeOnly(18, 0))
        });
}
