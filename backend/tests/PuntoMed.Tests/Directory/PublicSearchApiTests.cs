using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Directory.Application;
using PuntoMed.Modules.Directory.Domain;
using PuntoMed.Modules.Directory.Infrastructure;
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Domain;
using PuntoMed.Modules.Professionals.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Directory;

public sealed class PublicSearchApiTests(FictionalJwtApiFactory factory) : IClassFixture<FictionalJwtApiFactory>
{
    [Fact]
    public async Task Anonymous_search_combines_filters_shows_only_public_results_and_opens_both_details()
    {
        var directoryOptions = new DbContextOptionsBuilder<DirectoryDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var profileOptions = new DbContextOptionsBuilder<ProfessionalsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddScoped(_ => new DirectoryDbContext(directoryOptions));
            services.AddScoped(_ => new ProfessionalsDbContext(profileOptions));
        }));
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DirectoryDbContext>();
        var profiles = scope.ServiceProvider.GetRequiredService<ProfessionalsDbContext>();
        await new DirectoryDemoDataSeeder(db).SeedAsync();
        var cardio = await db.Specialties.SingleAsync(s => s.Name == "Cardiología");
        var pediatrics = await db.Specialties.SingleAsync(s => s.Name == "Pediatría");
        var capital = await db.Establishments.Include(c => c.Locality).SingleAsync(c => c.Name == "Clínica Demo Santa Lucía");
        var goya = await db.Establishments.SingleAsync(c => c.Name == "Consultorios Demo Plaza");
        var hidden = await db.Establishments.SingleAsync(c => !c.IsActive);
        Professional Add(string name, Establishment center, Specialty specialty, bool active = true, bool published = true)
        {
            var p = new Professional { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Name = name, EstablishmentId = center.Id,
                SpecialtyId = specialty.Id, IsActive = active, IsPublished = published, AcceptsPrivateCare = true };
            profiles.Add(p);
            return p;
        }
        var first = Add("A Demo", capital, cardio);
        var second = Add("B Demo", goya, cardio);
        var third = Add("C Demo", capital, pediatrics);
        Add("Borrador", goya, pediatrics, published: false);
        Add("Inactivo", goya, pediatrics, active: false);
        Add("Centro inactivo", hidden, cardio);
        await profiles.SaveChangesAsync();

        async Task<Guid[]> People(string query) =>
            (await client.GetFromJsonAsync<ProfessionalSearchResult[]>("/api/professionals/search" + query))!.Select(p => p.Id).ToArray();
        async Task<Guid[]> Centers(string query) =>
            (await client.GetFromJsonAsync<EstablishmentDto[]>("/api/directory/establishments/search" + query))!.Select(c => c.Id).ToArray();
        var bySpecialty = $"?specialtyId={cardio.Id}";
        var byLocality = $"?localityId={capital.LocalityId}";
        var both = bySpecialty + $"&localityId={capital.LocalityId}";
        Assert.Equal([first.Id, third.Id], await People($"?establishmentId={capital.Id}"));
        Assert.Equal([second.Id], await People($"?establishmentId={goya.Id}"));
        Assert.Empty(await People($"?establishmentId={hidden.Id}"));
        Assert.Empty(await People($"?establishmentId={Guid.NewGuid()}"));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/professionals/search?establishmentId=invalid")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/professionals/search?establishmentId=")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync($"/api/professionals/search?establishmentId={capital.Id}&establishmentId={goya.Id}")).StatusCode);
        Assert.Equal([first.Id, second.Id], await People(bySpecialty));
        Assert.Equal([first.Id, third.Id], await People(byLocality));
        Assert.Equal(first.Id, Assert.Single(await People(both)));
        Assert.Equal(capital.Id, Assert.Single(await Centers(both)));
        Assert.Equal(capital.Id, Assert.Single(await Centers($"?specialtyId={pediatrics.Id}")));
        Assert.Empty(await People($"?specialtyId={pediatrics.Id}&localityId={goya.LocalityId}"));
        Assert.Empty(await Centers($"?specialtyId={pediatrics.Id}&localityId={goya.LocalityId}"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/professionals/{first.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/directory/establishments/{capital.Id}")).StatusCode);

        capital.Locality.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Empty(await People(both));
        Assert.Empty(await Centers(both));
        cardio.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Empty(await People(bySpecialty));
        Assert.Empty(await Centers(bySpecialty));
    }

    [Fact]
    public async Task Anonymous_search_filters_by_active_coverage_combines_filters_and_handles_empty_or_inactive()
    {
        var directoryOptions = new DbContextOptionsBuilder<DirectoryDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var profileOptions = new DbContextOptionsBuilder<ProfessionalsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddScoped(_ => new DirectoryDbContext(directoryOptions));
            services.AddScoped(_ => new ProfessionalsDbContext(profileOptions));
        }));
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DirectoryDbContext>();
        var profiles = scope.ServiceProvider.GetRequiredService<ProfessionalsDbContext>();
        await new DirectoryDemoDataSeeder(db).SeedAsync();

        var cardio = await db.Specialties.SingleAsync(s => s.Name == "Cardiología");
        var pediatrics = await db.Specialties.SingleAsync(s => s.Name == "Pediatría");
        var capital = await db.Establishments.SingleAsync(c => c.Name == "Clínica Demo Santa Lucía");
        var goya = await db.Establishments.SingleAsync(c => c.Name == "Consultorios Demo Plaza");
        var osde = await db.Coverages.SingleAsync(c => c.Name == "OSDE");
        var pami = await db.Coverages.SingleAsync(c => c.Name == "PAMI");
        var ioscor = await db.Coverages.SingleAsync(c => c.Name == "IOSCOR");
        var galeno = await db.Coverages.SingleAsync(c => c.Name == "Galeno");
        var inactiveCoverage = await db.Coverages.SingleAsync(c => !c.IsActive);

        Professional Add(string name, Establishment center, Specialty specialty, Guid[] coverageIds, bool active = true, bool published = true)
        {
            var id = Guid.NewGuid();
            var p = new Professional
            {
                Id = id,
                UserId = Guid.NewGuid(),
                Name = name,
                EstablishmentId = center.Id,
                SpecialtyId = specialty.Id,
                IsActive = active,
                IsPublished = published,
                AcceptsPrivateCare = true,
                Coverages = coverageIds.Select(cid => new ProfessionalCoverage(id, cid)).ToList()
            };
            profiles.Add(p);
            return p;
        }

        var sofia = Add("Dra. Sofía Demo", capital, cardio, [ioscor.Id, osde.Id, inactiveCoverage.Id]);
        var martin = Add("Dr. Martín Ejemplo", goya, pediatrics, [ioscor.Id, pami.Id]);
        Add("Dra. Borrador", capital, cardio, [osde.Id, inactiveCoverage.Id], published: false);
        Add("Dr. Inactivo", goya, pediatrics, [pami.Id], active: false);
        await profiles.SaveChangesAsync();

        async Task<ProfessionalSearchResult[]> Search(string query = "") =>
            (await client.GetFromJsonAsync<ProfessionalSearchResult[]>("/api/professionals/search" + query))!;

        async Task<Guid[]> People(string query = "") =>
            (await Search(query)).Select(p => p.Id).ToArray();

        // Dos profesionales con distintas coberturas se distinguen al filtrar y devuelven solo sus coberturas activas
        var osdeResult = Assert.Single(await Search($"?coverageId={osde.Id}"));
        Assert.Equal(sofia.Id, osdeResult.Id);
        Assert.Equal(["IOSCOR", "OSDE"], osdeResult.Coverages.Select(c => c.Name).ToArray());
        Assert.Equal(martin.Id, Assert.Single(await People($"?coverageId={pami.Id}")));
        Assert.Equal([martin.Id, sofia.Id], await People($"?coverageId={ioscor.Id}"));

        // Limpiar el filtro recupera los resultados previos
        Assert.Equal([martin.Id, sofia.Id], await People());

        // Combinación con especialidad y localidad
        Assert.Equal(sofia.Id, Assert.Single(await People($"?localityId={capital.LocalityId}&specialtyId={cardio.Id}&coverageId={osde.Id}")));
        Assert.Empty(await People($"?localityId={goya.LocalityId}&specialtyId={cardio.Id}&coverageId={osde.Id}"));

        // Cero coincidencias, cobertura inexistente, vacía o inactiva devuelven lista vacía
        Assert.Empty(await People($"?coverageId={galeno.Id}"));
        Assert.Empty(await People($"?coverageId={Guid.NewGuid()}"));
        Assert.Empty(await People($"?coverageId={Guid.Empty}"));
        Assert.Empty(await People($"?coverageId={inactiveCoverage.Id}"));

        // Desactivar una cobertura previamente asociada a un profesional publicado la excluye de los resultados
        osde.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Empty(await People($"?coverageId={osde.Id}"));

        // Guid mal formado responde 400 Bad Request
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/professionals/search?coverageId=not-a-guid")).StatusCode);
    }

    [Fact]
    public async Task Anonymous_search_returns_seeded_coverages_for_demo_professionals()
    {
        var directoryOptions = new DbContextOptionsBuilder<DirectoryDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var profileOptions = new DbContextOptionsBuilder<ProfessionalsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddScoped(_ => new DirectoryDbContext(directoryOptions));
            services.AddScoped(_ => new ProfessionalsDbContext(profileOptions));
        }));
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var directoryDb = scope.ServiceProvider.GetRequiredService<DirectoryDbContext>();
        var professionalsDb = scope.ServiceProvider.GetRequiredService<ProfessionalsDbContext>();

        await new DirectoryDemoDataSeeder(directoryDb).SeedAsync();
        await new ProfessionalsDemoDataSeeder(professionalsDb, new DirectoryService(directoryDb)).SeedAsync();

        var results = await client.GetFromJsonAsync<ProfessionalSearchResult[]>("/api/professionals/search");

        Assert.NotNull(results);
        var sofia = Assert.Single(results, r => r.Name == "Dra. Sofía Demo");
        var martin = Assert.Single(results, r => r.Name == "Dr. Martín Ejemplo");

        Assert.Equal(["IOSCOR", "OSDE", "Swiss Medical"], sofia.Coverages.Select(c => c.Name).ToArray());
        foreach (var profile in new[] { sofia, martin })
        {
            var filtered = await client.GetFromJsonAsync<ProfessionalSearchResult[]>(
                $"/api/professionals/search?establishmentId={profile.Establishment.Id}&specialtyId={profile.Specialty.Id}&coverageId={profile.Coverages[0].Id}");
            Assert.Equal(profile.Id, Assert.Single(filtered!).Id);
        }
        Assert.Equal(["IOSCOR", "PAMI"], martin.Coverages.Select(c => c.Name).ToArray());
    }
}
