using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PuntoMed.Modules.Directory.Application;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Directory.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Directory;

/// <summary>
/// Guardia de 24 hs DECLARADA por el establecimiento: el filtro público solo muestra centros activos
/// que la declaran y el Admin puede editar el indicador. Datos del seeder: declaran guardia
/// Santa Lucía (Corrientes), Litoral (Goya), Norte (Resistencia) y el Hospital Regional, que está inactivo.
/// </summary>
public sealed class EmergencyDeclarationTests(FictionalJwtApiFactory factory) : IClassFixture<FictionalJwtApiFactory>
{
    private static readonly string[] DeclaringActiveCenters =
        ["Clínica Demo Santa Lucía", "Policlínico Demo Norte", "Sanatorio Demo del Litoral"];

    /// <summary>Puerto falso: "ofrecen la especialidad" los centros indicados.</summary>
    private sealed class StubSpecialtyLookup(params Guid[] establishmentIds) : IEstablishmentSpecialtyLookup
    {
        public Task<IReadOnlyCollection<Guid>> GetEstablishmentIdsAsync(
            Guid specialtyId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<Guid>>(establishmentIds);
    }

    private static DbContextOptions<DirectoryDbContext> InMemoryOptions() =>
        new DbContextOptionsBuilder<DirectoryDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    private static async Task<DirectoryDbContext> CreateSeededDbAsync()
    {
        var db = new DirectoryDbContext(InMemoryOptions());
        await new DirectoryDemoDataSeeder(db).SeedAsync();
        return db;
    }

    private static Task<Guid> CenterId(DirectoryDbContext db, string name) =>
        db.Establishments.Where(e => e.Name == name).Select(e => e.Id).SingleAsync();

    private static Task<Guid> LocalityId(DirectoryDbContext db, string name) =>
        db.Localities.Where(l => l.Name == name).Select(l => l.Id).SingleAsync();

    [Fact]
    public async Task Filter_shows_only_active_establishments_that_declare_emergency()
    {
        await using var db = await CreateSeededDbAsync();
        var service = new EstablishmentSearchService(db, new StubSpecialtyLookup());

        var result = await service.SearchAsync(null, null, true, default);

        Assert.Equal(DeclaringActiveCenters, result.Select(c => c.Name).Order().ToArray());
        Assert.All(result, c => Assert.True(c.HasEmergency24h));
        // El hospital inactivo declara guardia, pero un establecimiento inactivo nunca se muestra
        Assert.DoesNotContain(result, c => c.Name == "Hospital Demo Regional");
    }

    [Fact]
    public async Task Without_the_filter_the_flag_is_returned_but_nothing_is_hidden()
    {
        await using var db = await CreateSeededDbAsync();
        var service = new EstablishmentSearchService(db, new StubSpecialtyLookup());

        var result = await service.SearchAsync(null, null);

        Assert.Equal(6, result.Count);
        Assert.True(result.Single(c => c.Name == "Clínica Demo Santa Lucía").HasEmergency24h);
        Assert.False(result.Single(c => c.Name == "Centro Médico Demo Costanera").HasEmergency24h);
    }

    [Fact]
    public async Task Filter_combines_with_locality_and_gives_zero_results_when_nothing_matches()
    {
        await using var db = await CreateSeededDbAsync();
        var service = new EstablishmentSearchService(db, new StubSpecialtyLookup());

        var goya = await service.SearchAsync(await LocalityId(db, "Goya"), null, true, default);
        var posadas = await service.SearchAsync(await LocalityId(db, "Posadas"), null, true, default);

        Assert.Equal("Sanatorio Demo del Litoral", Assert.Single(goya).Name);
        Assert.Empty(posadas); // el único centro de Posadas no declara guardia
    }

    [Fact]
    public async Task Filter_combines_with_specialty()
    {
        await using var db = await CreateSeededDbAsync();
        var santaLucia = await CenterId(db, "Clínica Demo Santa Lucía");
        var costanera = await CenterId(db, "Centro Médico Demo Costanera"); // ofrece la especialidad, sin guardia
        var service = new EstablishmentSearchService(db, new StubSpecialtyLookup(santaLucia, costanera));

        var result = await service.SearchAsync(null, Guid.NewGuid(), true, default);

        Assert.Equal(santaLucia, Assert.Single(result).Id);
    }

    [Fact]
    public async Task Admin_deactivating_a_declaring_establishment_removes_it_from_the_filter()
    {
        await using var db = await CreateSeededDbAsync();
        var admin = new AdminDirectoryService(db);
        var service = new EstablishmentSearchService(db, new StubSpecialtyLookup());

        var saved = await admin.SetActiveAsync("establishments", await CenterId(db, "Policlínico Demo Norte"), false, default);
        var result = await service.SearchAsync(null, null, true, default);

        Assert.Equal(CatalogWriteStatus.Saved, saved.Status);
        Assert.DoesNotContain(result, c => c.Name == "Policlínico Demo Norte");
    }

    [Fact]
    public async Task Admin_sets_clears_and_preserves_the_indicator()
    {
        await using var db = await CreateSeededDbAsync();
        var admin = new AdminDirectoryService(db);
        var directory = new DirectoryService(db);
        var locality = await LocalityId(db, "Corrientes");

        // Alta con el indicador encendido
        var created = await admin.SaveEstablishmentAsync(null,
            new EstablishmentInput("Centro Demo Nuevo", "Calle Demo 1", "+54 379 000-0100", null, locality, true), default);
        Assert.Equal(CatalogWriteStatus.Saved, created.Status);
        var id = created.Id!.Value;
        Assert.True((await directory.GetEstablishmentAsync(id))!.HasEmergency24h);

        // Edición sin enviar el indicador (null): se conserva
        await admin.SaveEstablishmentAsync(id,
            new EstablishmentInput("Centro Demo Nuevo", "Calle Demo 2", "+54 379 000-0100", null, locality), default);
        Assert.True((await directory.GetEstablishmentAsync(id))!.HasEmergency24h);

        // Edición con false: se apaga
        await admin.SaveEstablishmentAsync(id,
            new EstablishmentInput("Centro Demo Nuevo", "Calle Demo 2", "+54 379 000-0100", null, locality, false), default);
        Assert.False((await directory.GetEstablishmentAsync(id))!.HasEmergency24h);

        // El listado de administración también lo expone
        var listed = (await admin.ListAsync(default)).Establishments.Single(e => e.Id == id);
        Assert.False(listed.HasEmergency24h);
    }

    [Fact]
    public async Task Anonymous_endpoint_filters_by_emergency_and_rejects_a_malformed_value()
    {
        var options = InMemoryOptions();
        await using var host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddScoped(_ => new DirectoryDbContext(options));
                services.RemoveAll<IEstablishmentSpecialtyLookup>();
                services.AddScoped<IEstablishmentSpecialtyLookup>(_ => new StubSpecialtyLookup());
            }));
        using var client = host.CreateClient();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            await new DirectoryDemoDataSeeder(scope.ServiceProvider.GetRequiredService<DirectoryDbContext>()).SeedAsync();
        }

        var all = await client.GetFromJsonAsync<EstablishmentDto[]>("/api/directory/establishments/search");
        var declaring = await client.GetFromJsonAsync<EstablishmentDto[]>("/api/directory/establishments/search?emergency24h=true");
        using var malformed = await client.GetAsync("/api/directory/establishments/search?emergency24h=quizas");

        Assert.Equal(6, all!.Length);
        Assert.Equal(DeclaringActiveCenters, declaring!.Select(c => c.Name).Order().ToArray());
        Assert.All(declaring, c => Assert.True(c.HasEmergency24h));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
    }
}
