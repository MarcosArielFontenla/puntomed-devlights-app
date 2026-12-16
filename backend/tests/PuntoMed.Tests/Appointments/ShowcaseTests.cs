using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Infrastructure;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Appointments;

public sealed partial class BookingApiTests
{
    private sealed class SundayNight : TimeProvider
    {
        // Lunes UTC, domingo 23:59 en Argentina.
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 14, 2, 59, 0, TimeSpan.Zero);
    }

    [BookingPostgresFact]
    public async Task Demo_profiles_are_stable_and_have_six_distinct_specialties()
    {
        await using var host = await StartAppointmentsHostAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var seed = scope.ServiceProvider.GetRequiredService<ProfessionalsDemoDataSeeder>();
        var ids = await seed.SeedShowcaseAsync(default);
        Assert.Equal(ids, await seed.SeedShowcaseAsync(default));
        var profiles = await scope.ServiceProvider.GetRequiredService<PublicProfessionalSearch>().SearchAsync(null, null);
        var showcase = profiles.Where(p => ids.Contains(p.Id)).ToArray();
        Assert.Equal(6, showcase.Length);
        Assert.Equal(6, showcase.Select(p => p.Specialty.Id).Distinct().Count());
        var empty = Assert.Single(profiles, p => p.Name == "Luis Demo" && !ids.Contains(p.Id));
        var services = scope.ServiceProvider;
        var weeks = services.GetRequiredService<IWeeklyScheduleInitializer>();
        var availability = new PublicAvailabilityService(services.GetRequiredService<IWeeklyScheduleStore>(),
            services.GetRequiredService<IPublicProfessionalVisibilityLookup>(),
            services.GetRequiredService<IProfessionalOccupancyLookup>(), new SundayNight());
        foreach (var id in ids)
        {
            await weeks.InitializeAsync(id, DemoWeek.ShowcaseHours(), default);
            Assert.False(await weeks.InitializeAsync(id, DemoWeek.ShowcaseHours(), default));
            var week = await availability.GetAvailableSlotsAsync(id, 7);
            Assert.Equal(5, week!.Days.Count);
            Assert.Equal(new DateOnly(2026, 12, 14), week.Days[0].Date);
            Assert.All(week.Days, day =>
            {
                Assert.Equal(12, day.Slots.Count);
                Assert.Equal("09:00", day.Slots[0].LocalStartTime);
                Assert.Equal("15:00", day.Slots[6].LocalStartTime);
            });
        }
        Assert.Empty((await availability.GetAvailableSlotsAsync(empty.Id, 7))!.Days);
    }
}
