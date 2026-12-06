using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PuntoMed.API.Authentication;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Identity.Application.Authentication;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Domain;
using Xunit;

namespace PuntoMed.Tests;

public sealed class OwnProfessionalProfileTests(FictionalJwtApiFactory factory)
    : IClassFixture<FictionalJwtApiFactory>
{
    private static readonly Guid SpecialtyId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid EstablishmentId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid LocationId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid CoverageAId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid CoverageBId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task GetByUserIdAsync_returns_null_when_professional_is_inactive()
    {
        var userId = Guid.NewGuid();
        var store = new InMemoryOwnProfessionalStore(
        [
            CreateProfessional(Guid.NewGuid(), userId, isActive: false, isPublished: true),
        ]);
        var service = new OwnProfessionalProfileService(store, new StubDirectoryLookup(_ => CreateDirectoryData()));

        var result = await service.GetByUserIdAsync(userId, CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Get_me_returns_own_active_professional_profile()
    {
        var userId = Guid.NewGuid();
        var store = new InMemoryOwnProfessionalStore(
        [
            CreateProfessional(Guid.NewGuid(), userId, isActive: true, isPublished: false),
        ]);
        using var client = CreateAuthenticatedClient(store, userId, IdentityRoles.Professional);

        var response = await client.GetAsync("/api/professionals/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var profile = json.RootElement;
        Assert.Equal("Dra. Test", profile.GetProperty("name").GetString());
        Assert.Equal("inicial@puntomed.test", profile.GetProperty("contact").GetString());
        Assert.False(profile.GetProperty("isPublished").GetBoolean());
        Assert.Equal(SpecialtyId, profile.GetProperty("specialty").GetProperty("id").GetGuid());
        Assert.Equal("Cardiología", profile.GetProperty("specialty").GetProperty("name").GetString());
        Assert.Equal(EstablishmentId, profile.GetProperty("establishment").GetProperty("id").GetGuid());
        Assert.Equal("Clínica Demo", profile.GetProperty("establishment").GetProperty("name").GetString());
        Assert.Equal(CoverageAId, profile.GetProperty("coverages")[0].GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public async Task Get_me_returns_not_found_when_profile_is_missing_or_inactive(
        bool includeProfile,
        bool isActive)
    {
        var userId = Guid.NewGuid();
        Professional[] professionals = includeProfile
            ? [CreateProfessional(Guid.NewGuid(), userId, isActive, isPublished: true)]
            : [];
        var store = new InMemoryOwnProfessionalStore(professionals);
        using var client = CreateAuthenticatedClient(store, userId, IdentityRoles.Professional);

        var response = await client.GetAsync("/api/professionals/me");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateByUserIdAsync_updates_fields_and_coverages_without_changing_isPublished_or_isActive()
    {
        var professionalId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var store = new InMemoryOwnProfessionalStore(
        [
            CreateProfessional(professionalId, userId, isActive: true, isPublished: false),
        ]);
        var service = new OwnProfessionalProfileService(store, new StubDirectoryLookup(_ => CreateDirectoryData()));

        var command = new UpdateOwnProfessionalProfileCommand(
            "  nuevo.contacto@puntomed.test  ",
            SpecialtyId,
            EstablishmentId,
            AcceptsPrivateCare: false,
            CoverageIds: [CoverageAId, CoverageBId, CoverageAId]);

        var result = await service.UpdateByUserIdAsync(userId, command, CancellationToken.None);

        Assert.Equal(UpdateOwnProfessionalProfileStatus.Updated, result.Status);
        Assert.NotNull(result.Profile);
        Assert.Equal("nuevo.contacto@puntomed.test", result.Profile.Contact);
        Assert.False(result.Profile.AcceptsPrivateCare);
        Assert.False(result.Profile.IsPublished);
        Assert.Equal(2, result.Profile.Coverages.Count);

        var persisted = await store.FindByUserIdAsync(userId, CancellationToken.None);
        Assert.NotNull(persisted);
        Assert.True(persisted.IsActive);
        Assert.False(persisted.IsPublished);
        Assert.Equal("nuevo.contacto@puntomed.test", persisted.Contact);
        Assert.Equal(2, persisted.Coverages.Count);
    }

    [Fact]
    public async Task UpdateByUserIdAsync_rejects_when_no_coverages_and_no_private_care()
    {
        var userId = Guid.NewGuid();
        var store = new InMemoryOwnProfessionalStore(
        [
            CreateProfessional(Guid.NewGuid(), userId, isActive: true, isPublished: true),
        ]);
        var service = new OwnProfessionalProfileService(store, new StubDirectoryLookup(_ => CreateDirectoryData()));

        var command = new UpdateOwnProfessionalProfileCommand(
            "contacto@puntomed.test",
            SpecialtyId,
            EstablishmentId,
            AcceptsPrivateCare: false,
            CoverageIds: []);

        var result = await service.UpdateByUserIdAsync(userId, command, CancellationToken.None);

        Assert.Equal(UpdateOwnProfessionalProfileStatus.ValidationFailed, result.Status);
        Assert.NotNull(result.Errors);
        Assert.True(result.Errors.ContainsKey("coverageIds"));
    }

    [Fact]
    public async Task UpdateByUserIdAsync_rejects_empty_guid_in_coverages()
    {
        var userId = Guid.NewGuid();
        var store = new InMemoryOwnProfessionalStore(
        [
            CreateProfessional(Guid.NewGuid(), userId, isActive: true, isPublished: true),
        ]);
        var service = new OwnProfessionalProfileService(store, new StubDirectoryLookup(_ => CreateDirectoryData()));

        var command = new UpdateOwnProfessionalProfileCommand(
            "contacto@puntomed.test",
            SpecialtyId,
            EstablishmentId,
            AcceptsPrivateCare: true,
            CoverageIds: [Guid.Empty]);

        var result = await service.UpdateByUserIdAsync(userId, command, CancellationToken.None);

        Assert.Equal(UpdateOwnProfessionalProfileStatus.ValidationFailed, result.Status);
        Assert.NotNull(result.Errors);
        Assert.True(result.Errors.ContainsKey("coverageIds"));
    }

    [Fact]
    public async Task UpdateByUserIdAsync_rejects_inactive_or_missing_specialty_or_establishment()
    {
        var userId = Guid.NewGuid();
        var store = new InMemoryOwnProfessionalStore(
        [
            CreateProfessional(Guid.NewGuid(), userId, isActive: true, isPublished: true),
        ]);
        var service = new OwnProfessionalProfileService(store, new StubDirectoryLookup(_ => null));

        var command = new UpdateOwnProfessionalProfileCommand(
            "contacto@puntomed.test",
            SpecialtyId,
            EstablishmentId,
            AcceptsPrivateCare: true,
            CoverageIds: []);

        var result = await service.UpdateByUserIdAsync(userId, command, CancellationToken.None);

        Assert.Equal(UpdateOwnProfessionalProfileStatus.ValidationFailed, result.Status);
        Assert.NotNull(result.Errors);
        Assert.True(result.Errors.ContainsKey("directory"));
    }

    [Fact]
    public async Task UpdateByUserIdAsync_rejects_inactive_or_missing_coverage()
    {
        var userId = Guid.NewGuid();
        var store = new InMemoryOwnProfessionalStore(
        [
            CreateProfessional(Guid.NewGuid(), userId, isActive: true, isPublished: true),
        ]);
        // Directory devuelve solo CoverageAId, simulando que CoverageBId está inactiva o no existe.
        var service = new OwnProfessionalProfileService(
            store,
            new StubDirectoryLookup(_ => CreateDirectoryData([CoverageAId])));

        var command = new UpdateOwnProfessionalProfileCommand(
            "contacto@puntomed.test",
            SpecialtyId,
            EstablishmentId,
            AcceptsPrivateCare: true,
            CoverageIds: [CoverageAId, CoverageBId]);

        var result = await service.UpdateByUserIdAsync(userId, command, CancellationToken.None);

        Assert.Equal(UpdateOwnProfessionalProfileStatus.ValidationFailed, result.Status);
        Assert.NotNull(result.Errors);
        Assert.True(result.Errors.ContainsKey("coverageIds"));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public async Task Endpoints_require_authentication(string method)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/professionals/me");
        if (method == "PUT")
        {
            request.Content = JsonContent.Create(new
            {
                contact = "test@puntomed.test",
                specialtyId = SpecialtyId,
                establishmentId = EstablishmentId,
                acceptsPrivateCare = true,
                coverageIds = Array.Empty<Guid>()
            });
        }

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public async Task Endpoints_forbid_non_professional_roles(string method)
    {
        var store = new InMemoryOwnProfessionalStore([]);
        using var client = CreateAuthenticatedClient(store, Guid.NewGuid(), IdentityRoles.Patient);

        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/professionals/me");
        if (method == "PUT")
        {
            request.Content = JsonContent.Create(new
            {
                contact = "test@puntomed.test",
                specialtyId = SpecialtyId,
                establishmentId = EstablishmentId,
                acceptsPrivateCare = true,
                coverageIds = Array.Empty<Guid>()
            });
        }

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Put_me_updates_only_authenticated_professional_and_ignores_isPublished_in_body()
    {
        var ownUserId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var ownProfessionalId = Guid.NewGuid();
        var otherProfessionalId = Guid.NewGuid();

        var store = new InMemoryOwnProfessionalStore(
        [
            CreateProfessional(ownProfessionalId, ownUserId, isActive: true, isPublished: false),
            CreateProfessional(otherProfessionalId, otherUserId, isActive: true, isPublished: true, contact: "other@puntomed.test"),
        ]);

        using var client = CreateAuthenticatedClient(store, ownUserId, IdentityRoles.Professional);

        var response = await client.PutAsJsonAsync("/api/professionals/me", new
        {
            id = otherProfessionalId,
            userId = otherUserId,
            isPublished = true,
            isActive = false,
            contact = "actualizado@puntomed.test",
            specialtyId = SpecialtyId,
            establishmentId = EstablishmentId,
            acceptsPrivateCare = false,
            coverageIds = new[] { CoverageAId }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(ownProfessionalId, json.RootElement.GetProperty("id").GetGuid());
        Assert.Equal("actualizado@puntomed.test", json.RootElement.GetProperty("contact").GetString());
        Assert.False(json.RootElement.GetProperty("isPublished").GetBoolean());

        var other = await store.FindByUserIdAsync(otherUserId, CancellationToken.None);
        Assert.NotNull(other);
        Assert.Equal("other@puntomed.test", other.Contact);
    }

    [Fact]
    public async Task Put_me_returns_400_when_validation_fails()
    {
        var ownUserId = Guid.NewGuid();
        var store = new InMemoryOwnProfessionalStore(
        [
            CreateProfessional(Guid.NewGuid(), ownUserId, isActive: true, isPublished: false),
        ]);

        using var client = CreateAuthenticatedClient(store, ownUserId, IdentityRoles.Professional);

        var response = await client.PutAsJsonAsync("/api/professionals/me", new
        {
            contact = "   ",
            specialtyId = SpecialtyId,
            establishmentId = EstablishmentId,
            acceptsPrivateCare = false,
            coverageIds = Array.Empty<Guid>()
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private HttpClient CreateAuthenticatedClient(
        InMemoryOwnProfessionalStore store,
        Guid userId,
        string role)
    {
        var customFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IProfessionalStore>();
                services.AddSingleton<IProfessionalStore>(store);
                services.RemoveAll<IProfessionalDirectoryLookup>();
                services.AddSingleton<IProfessionalDirectoryLookup>(
                    new StubDirectoryLookup(ids => CreateDirectoryData(ids.ToArray())));

                services.AddAuthentication("TestScheme")
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestScheme", _ => { });
                services.PostConfigure<AuthenticationOptions>(options =>
                {
                    options.DefaultAuthenticateScheme = "TestScheme";
                    options.DefaultChallengeScheme = "TestScheme";
                    options.DefaultForbidScheme = "TestScheme";
                });
            });
        });

        var client = customFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("TestScheme", $"{userId:D}|{role}");
        return client;
    }

    private static Professional CreateProfessional(
        Guid id,
        Guid userId,
        bool isActive,
        bool isPublished,
        string contact = "inicial@puntomed.test")
    {
        return new Professional
        {
            Id = id,
            UserId = userId,
            SpecialtyId = SpecialtyId,
            EstablishmentId = EstablishmentId,
            Name = "Dra. Test",
            Contact = contact,
            AcceptsPrivateCare = true,
            IsActive = isActive,
            IsPublished = isPublished,
            Coverages = [new ProfessionalCoverage(id, CoverageAId)],
        };
    }

    private static ProfessionalDirectoryData CreateDirectoryData(Guid[]? activeCoverages = null)
    {
        var coverages = (activeCoverages ?? [CoverageAId, CoverageBId])
            .Select(id => new CatalogItem(id, id == CoverageAId ? "IOSCOR" : "OSDE"))
            .ToArray();

        return new ProfessionalDirectoryData(
            new CatalogItem(SpecialtyId, "Cardiología"),
            new EstablishmentDetails(
                EstablishmentId,
                "Clínica Demo",
                "Av. Siempre Viva 123",
                "+54 379 400-0000",
                new CatalogItem(LocationId, "Corrientes"),
                "Corrientes"),
            coverages);
    }

    private sealed class InMemoryOwnProfessionalStore(IEnumerable<Professional> professionals) : IProfessionalStore
    {
        private readonly List<Professional> _items = professionals.ToList();

        public Task<Professional?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult(_items.FirstOrDefault(p => p.Id == id));

        public Task<Professional?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken)
            => Task.FromResult(_items.FirstOrDefault(p => p.UserId == userId));

        public Task UpdateOwnProfileAsync(
            Professional professional,
            IReadOnlyCollection<Guid> coverageIds,
            CancellationToken cancellationToken)
        {
            var existing = _items.First(p => p.Id == professional.Id);
            existing.UpdateOwnProfile(
                professional.Contact,
                professional.SpecialtyId,
                professional.EstablishmentId,
                professional.AcceptsPrivateCare);

            existing.Coverages.Clear();
            foreach (var coverageId in coverageIds.Distinct())
            {
                existing.Coverages.Add(new ProfessionalCoverage(existing.Id, coverageId));
            }

            return Task.CompletedTask;
        }
    }

    private sealed class StubDirectoryLookup(Func<IReadOnlyCollection<Guid>, ProfessionalDirectoryData?> factory)
        : IProfessionalDirectoryLookup
    {
        public Task<ProfessionalDirectoryData?> FindAsync(
            Guid specialtyId,
            Guid establishmentId,
            IReadOnlyCollection<Guid> coverageIds,
            CancellationToken cancellationToken)
            => Task.FromResult(factory(coverageIds));
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header) ||
                header.Scheme != "TestScheme" ||
                string.IsNullOrWhiteSpace(header.Parameter))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var parts = header.Parameter.Split('|');
            var userId = Guid.Parse(parts[0]);
            var role = parts[1];

            Context.Features.Set(new CurrentAccount(userId, role, null));
            var identity = new ClaimsIdentity(
                [new Claim("sub", userId.ToString("D")), new Claim("role", role)],
                Scheme.Name,
                "sub",
                "role");

            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
