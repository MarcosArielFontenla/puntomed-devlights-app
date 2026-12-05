using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Professionals;
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Domain;
using PuntoMed.Modules.Professionals.Infrastructure;
using Xunit;

namespace PuntoMed.Tests;

public sealed class PublicProfessionalProfileTests(FictionalJwtApiFactory factory)
    : IClassFixture<FictionalJwtApiFactory>
{
    private static readonly Guid PublishedDoctorAId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid UnpublishedDoctorId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task GetByIdAsync_returns_enriched_profile_for_published_professional()
    {
        var professionalId = Guid.NewGuid();
        var specialtyId = Guid.NewGuid();
        var establishmentId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var coverageA = Guid.NewGuid();
        var coverageB = Guid.NewGuid();

        var store = new InMemoryProfessionalStore(
        [
            new Professional
            {
                Id = professionalId,
                UserId = Guid.NewGuid(),
                SpecialtyId = specialtyId,
                EstablishmentId = establishmentId,
                Name = "Dra. Test Unit",
                Contact = "unit@puntomed.test",
                AcceptsPrivateCare = true,
                IsActive = true,
                IsPublished = true,
                Coverages =
                [
                    new(professionalId, coverageA),
                    new(professionalId, coverageB),
                    new(professionalId, coverageA),
                ],
            },
        ]);

        var expectedDirectoryData = new ProfessionalDirectoryData(
            new CatalogItem(specialtyId, "Cardiología"),
            new EstablishmentDetails(
                establishmentId,
                "Instituto Demo",
                "Calle Falsa 123",
                "+54 379 400-9999",
                new CatalogItem(locationId, "Corrientes Capital"),
                "Corrientes"),
            [
                new CatalogItem(coverageA, "Obra Social A"),
                new CatalogItem(coverageB, "Prepaga B"),
            ]);

        var lookup = new RecordingDirectoryLookup(_ => expectedDirectoryData);
        var service = new PublicProfessionalProfileService(store, lookup);

        var result = await service.GetByIdAsync(professionalId, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(professionalId, result.Id);
        Assert.Equal("Dra. Test Unit", result.Name);
        Assert.Equal("unit@puntomed.test", result.Contact);
        Assert.True(result.AcceptsPrivateCare);
        Assert.Equal("Cardiología", result.Specialty.Name);
        Assert.Equal("Instituto Demo", result.Establishment.Name);
        Assert.Equal("Corrientes Capital", result.Establishment.Location.Name);
        Assert.Equal("Corrientes", result.Establishment.Province);
        Assert.Equal(2, result.Coverages.Count);

        Assert.Equal(1, lookup.CallCount);
        Assert.Equal(specialtyId, lookup.LastSpecialtyId);
        Assert.Equal(establishmentId, lookup.LastEstablishmentId);
        Assert.Equal([coverageA, coverageB], lookup.LastCoverageIds);
    }

    [Fact]
    public async Task GetByIdAsync_returns_null_when_professional_does_not_exist()
    {
        var store = new InMemoryProfessionalStore([]);
        var lookup = new RecordingDirectoryLookup(_ => null);
        var service = new PublicProfessionalProfileService(store, lookup);

        var result = await service.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Null(result);
        Assert.Equal(0, lookup.CallCount);
    }

    [Fact]
    public async Task GetByIdAsync_returns_null_for_empty_guid()
    {
        var store = new InMemoryProfessionalStore([]);
        var lookup = new RecordingDirectoryLookup(_ => null);
        var service = new PublicProfessionalProfileService(store, lookup);

        var result = await service.GetByIdAsync(Guid.Empty, CancellationToken.None);

        Assert.Null(result);
        Assert.Equal(0, lookup.CallCount);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task GetByIdAsync_returns_null_unless_professional_is_active_and_published(
        bool isActive, bool isPublished)
    {
        var professionalId = Guid.NewGuid();
        var store = new InMemoryProfessionalStore(
        [
            new Professional
            {
                Id = professionalId,
                UserId = Guid.NewGuid(),
                SpecialtyId = Guid.NewGuid(),
                EstablishmentId = Guid.NewGuid(),
                Name = "Dr. Oculto",
                Contact = "oculto@puntomed.test",
                AcceptsPrivateCare = false,
                IsActive = isActive,
                IsPublished = isPublished,
                Coverages = [],
            },
        ]);
        var lookup = new RecordingDirectoryLookup(_ => throw new InvalidOperationException("No debería llamarse"));
        var service = new PublicProfessionalProfileService(store, lookup);

        var result = await service.GetByIdAsync(professionalId, CancellationToken.None);

        Assert.Null(result);
        Assert.Equal(0, lookup.CallCount);
    }

    [Fact]
    public async Task GetByIdAsync_returns_null_when_directory_lookup_returns_null()
    {
        var professionalId = Guid.NewGuid();
        var store = new InMemoryProfessionalStore(
        [
            new Professional
            {
                Id = professionalId,
                UserId = Guid.NewGuid(),
                SpecialtyId = Guid.NewGuid(),
                EstablishmentId = Guid.NewGuid(),
                Name = "Dra. Sin Establecimiento Activo",
                Contact = "sinest@puntomed.test",
                AcceptsPrivateCare = true,
                IsPublished = true,
                Coverages = [],
            },
        ]);
        var lookup = new RecordingDirectoryLookup(_ => null);
        var service = new PublicProfessionalProfileService(store, lookup);

        var result = await service.GetByIdAsync(professionalId, CancellationToken.None);

        Assert.Null(result);
        Assert.Equal(1, lookup.CallCount);
    }

    [Fact]
    public async Task Get_public_profile_endpoint_returns_200_with_fake_directory_lookup()
    {
        var fakeLookup = new RecordingDirectoryLookup(query => new ProfessionalDirectoryData(
            new CatalogItem(query.SpecialtyId, "Clínica Médica Fake"),
            new EstablishmentDetails(
                query.EstablishmentId,
                "Clínica Test Integration",
                "Av. Test 789",
                "+54 379 400-3000",
                new CatalogItem(Guid.Parse("88888888-8888-8888-8888-888888888888"), "Resistencia"),
                "Chaco"),
            query.CoverageIds
                .Select((coverageId, index) => new CatalogItem(coverageId, $"Cobertura Fake {index + 1}"))
                .ToArray()));

        using var customFactory = CreateFactory(CreateDefaultStore(), fakeLookup);
        using var client = customFactory.CreateClient();

        using var response = await client.GetAsync($"/api/professionals/{PublishedDoctorAId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        var root = json.RootElement;

        Assert.Equal(PublishedDoctorAId, root.GetProperty("id").GetGuid());
        Assert.Equal("Dra. Prueba A", root.GetProperty("name").GetString());
        Assert.True(root.GetProperty("acceptsPrivateCare").GetBoolean());
        Assert.Equal("Clínica Médica Fake", root.GetProperty("specialty").GetProperty("name").GetString());
        Assert.Equal("Clínica Test Integration", root.GetProperty("establishment").GetProperty("name").GetString());
        Assert.Equal("Resistencia", root.GetProperty("establishment").GetProperty("location").GetProperty("name").GetString());
        Assert.Equal("Chaco", root.GetProperty("establishment").GetProperty("province").GetString());
        Assert.Equal(2, root.GetProperty("coverages").GetArrayLength());

        Assert.False(root.TryGetProperty("userId", out _));
        Assert.False(root.TryGetProperty("isPublished", out _));
        Assert.False(root.TryGetProperty("isActive", out _));
        Assert.Equal(1, fakeLookup.CallCount);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Get_public_profile_endpoint_returns_404_for_hidden_profiles(bool isActive, bool isPublished)
    {
        var fakeLookup = new RecordingDirectoryLookup(_ => null);
        using var customFactory = CreateFactory(
            new InMemoryProfessionalStore(
            [
                new Professional { Id = UnpublishedDoctorId, IsActive = isActive, IsPublished = isPublished },
            ]),
            fakeLookup);
        using var client = customFactory.CreateClient();

        using var response = await client.GetAsync($"/api/professionals/{UnpublishedDoctorId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, fakeLookup.CallCount);
    }

    [Fact]
    public async Task Get_public_profile_endpoint_returns_404_problem_details_when_not_found()
    {
        var fakeLookup = new RecordingDirectoryLookup(_ => null);
        using var customFactory = CreateFactory(CreateDefaultStore(), fakeLookup);
        using var client = customFactory.CreateClient();

        using var response = await client.GetAsync($"/api/professionals/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Get_public_profile_endpoint_returns_404_when_directory_returns_null()
    {
        var fakeLookup = new RecordingDirectoryLookup(_ => null);
        using var customFactory = CreateFactory(CreateDefaultStore(), fakeLookup);
        using var client = customFactory.CreateClient();

        using var response = await client.GetAsync($"/api/professionals/{PublishedDoctorAId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(1, fakeLookup.CallCount);
    }

    [Fact]
    public void AddProfessionalsModule_and_AddDirectoryModule_register_real_ef_store_and_lookup()
    {
        var services = new ServiceCollection();
        const string connectionString = "Host=localhost;Database=puntomed;Username=postgres;Password=postgres";

        services.AddDirectoryModule(connectionString);
        services.AddProfessionalsModule(connectionString);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var store = scope.ServiceProvider.GetRequiredService<IProfessionalStore>();
        var lookup = scope.ServiceProvider.GetRequiredService<IProfessionalDirectoryLookup>();
        var dbContext = scope.ServiceProvider.GetRequiredService<ProfessionalsDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<PublicProfessionalProfileService>();
        var seeder = scope.ServiceProvider.GetRequiredService<ProfessionalsDemoDataSeeder>();

        Assert.IsType<EfProfessionalStore>(store);
        Assert.NotNull(lookup);
        Assert.NotNull(dbContext);
        Assert.NotNull(service);
        Assert.NotNull(seeder);
    }

    private WebApplicationFactory<Program> CreateFactory(
        IProfessionalStore store,
        IProfessionalDirectoryLookup lookup) =>
        factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddAuthorization(options => options.FallbackPolicy =
                    new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
                services.RemoveAll<IProfessionalStore>();
                services.AddScoped(_ => store);
                services.RemoveAll<IProfessionalDirectoryLookup>();
                services.AddScoped(_ => lookup);
            }));

    private static InMemoryProfessionalStore CreateDefaultStore() => new(
    [
        new Professional
        {
            Id = PublishedDoctorAId,
            UserId = Guid.NewGuid(),
            SpecialtyId = Guid.NewGuid(),
            EstablishmentId = Guid.NewGuid(),
            Name = "Dra. Prueba A",
            Contact = "prueba.a@puntomed.test",
            AcceptsPrivateCare = true,
            IsPublished = true,
            Coverages =
            [
                new(PublishedDoctorAId, Guid.NewGuid()),
                new(PublishedDoctorAId, Guid.NewGuid()),
            ],
        },
    ]);

    private sealed class InMemoryProfessionalStore(IEnumerable<Professional> professionals) : IProfessionalStore
    {
        private readonly Dictionary<Guid, Professional> _byId = professionals.ToDictionary(p => p.Id);

        public Task<Professional?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_byId.GetValueOrDefault(id));

        public Task<Professional?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(_byId.Values.FirstOrDefault(p => p.UserId == userId));

        public Task UpdateOwnProfileAsync(
            Professional professional,
            IReadOnlyCollection<Guid> coverageIds,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class RecordingDirectoryLookup(
        Func<LookupQuery, ProfessionalDirectoryData?> handler) : IProfessionalDirectoryLookup
    {
        public int CallCount { get; private set; }
        public Guid LastSpecialtyId { get; private set; }
        public Guid LastEstablishmentId { get; private set; }
        public IReadOnlyCollection<Guid> LastCoverageIds { get; private set; } = [];

        public Task<ProfessionalDirectoryData?> FindAsync(
            Guid specialtyId,
            Guid establishmentId,
            IReadOnlyCollection<Guid> coverageIds,
            CancellationToken cancellationToken)
        {
            CallCount++;
            LastSpecialtyId = specialtyId;
            LastEstablishmentId = establishmentId;
            LastCoverageIds = coverageIds;

            return Task.FromResult(handler(new LookupQuery(specialtyId, establishmentId, coverageIds)));
        }
    }

    private sealed record LookupQuery(
        Guid SpecialtyId,
        Guid EstablishmentId,
        IReadOnlyCollection<Guid> CoverageIds);
}
