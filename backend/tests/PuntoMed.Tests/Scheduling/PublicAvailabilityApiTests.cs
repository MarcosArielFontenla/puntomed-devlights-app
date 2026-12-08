using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;
using Xunit;

namespace PuntoMed.Tests.Scheduling;

public sealed class PublicAvailabilityApiTests(FictionalJwtApiFactory factory)
    : IClassFixture<FictionalJwtApiFactory>
{
    private static readonly Guid PublishedProfessionalId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid UnpublishedProfessionalId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Get_availability_is_anonymous_and_returns_local_slots_with_utc_instants()
    {
        await using var customFactory = CreateFactory(
            intervals: [new WorkingInterval(1, new TimeOnly(9, 0), new TimeOnly(10, 0))],
            utcNow: new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.FromHours(-3)));

        using var client = customFactory.CreateClient();
        using var response = await client.GetAsync($"/api/professionals/{PublishedProfessionalId}/availability?days=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PublicAvailabilityResponse>();
        Assert.NotNull(payload);
        Assert.Equal(PublishedProfessionalId, payload.ProfessionalId);
        Assert.Equal("America/Argentina/Buenos_Aires", payload.TimeZone);
        var day = Assert.Single(payload.Days);
        Assert.Equal(new DateOnly(2026, 12, 7), day.Date);
        Assert.Equal(["09:00", "09:30"], day.Slots.Select(s => s.LocalStartTime));
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero), day.Slots[0].StartsAtUtc);
    }

    [Fact]
    public async Task Get_availability_returns_404_for_unpublished_or_inactive_professional()
    {
        await using var customFactory = CreateFactory(
            intervals: [new WorkingInterval(1, new TimeOnly(9, 0), new TimeOnly(10, 0))],
            utcNow: new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.FromHours(-3)));

        using var client = customFactory.CreateClient();
        using var response = await client.GetAsync($"/api/professionals/{UnpublishedProfessionalId}/availability");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_availability_returns_400_when_days_is_out_of_range()
    {
        await using var customFactory = CreateFactory(
            intervals: [],
            utcNow: new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.FromHours(-3)));

        using var client = customFactory.CreateClient();
        using var response = await client.GetAsync($"/api/professionals/{PublishedProfessionalId}/availability?days=31");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory(
        IReadOnlyList<WorkingInterval> intervals,
        DateTimeOffset utcNow) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IWeeklyScheduleStore>();
                services.RemoveAll<IPublicProfessionalVisibilityLookup>();
                services.RemoveAll<IProfessionalOccupancyLookup>();
                services.RemoveAll<TimeProvider>();

                services.AddSingleton<IWeeklyScheduleStore>(new StubScheduleStore(intervals));
                services.AddSingleton<IPublicProfessionalVisibilityLookup>(new StubVisibilityLookup());
                services.AddSingleton<IProfessionalOccupancyLookup>(new StubOccupancyLookup());
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(utcNow));
            });
        });

    private sealed class StubScheduleStore(IReadOnlyList<WorkingInterval> intervals) : IWeeklyScheduleStore
    {
        public Task<IReadOnlyList<WorkingInterval>> GetAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(intervals);

        public Task<IReadOnlyList<WorkingInterval>> ReplaceAsync(Guid professionalId, IEnumerable<WorkingInterval> replacement, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubVisibilityLookup : IPublicProfessionalVisibilityLookup
    {
        public Task<bool> IsPubliclyAvailableAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(professionalId == PublishedProfessionalId);
    }

    private sealed class StubOccupancyLookup : IProfessionalOccupancyLookup
    {
        public Task<IReadOnlyList<OccupiedTimeRange>> GetOccupiedRangesAsync(
            Guid professionalId,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OccupiedTimeRange>>([]);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow.ToUniversalTime();
    }
}
