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
}
