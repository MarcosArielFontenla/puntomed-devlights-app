using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Directory.Application;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Directory.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Directory;

/// <summary>
/// Pruebas de la búsqueda de establecimientos y del contrato público IDirectorySearchLookup.
/// Usan los datos demo del seeder: 6 establecimientos activos y "Hospital Demo Regional" inactivo.
/// </summary>
public class EstablishmentSearchTests
{
    private static DirectoryDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<DirectoryDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new DirectoryDbContext(options);
    }

    private static async Task<DirectoryDbContext> CreateSeededDbAsync()
    {
        var db = CreateDb();
        await new DirectoryDemoDataSeeder(db).SeedAsync();
        return db;
    }

    private static Task<Guid> CenterId(DirectoryDbContext db, string name) =>
        db.Establishments.Where(e => e.Name == name).Select(e => e.Id).SingleAsync();

    private static Task<Guid> LocalityId(DirectoryDbContext db, string name) =>
        db.Localities.Where(l => l.Name == name).Select(l => l.Id).SingleAsync();

    /// <summary>Puerto falso: "devuelve" los establecimientos que le indiquemos, sin tocar Professionals.</summary>
    private sealed class FakeSpecialtyLookup(params Guid[] establishmentIds) : IEstablishmentSpecialtyLookup
    {
        public int CallCount { get; private set; }
        public Guid? LastSpecialtyId { get; private set; }

        public Task<IReadOnlyCollection<Guid>> GetEstablishmentIdsAsync(
            Guid specialtyId, CancellationToken cancellationToken)
        {
            CallCount++;
            LastSpecialtyId = specialtyId;
            return Task.FromResult<IReadOnlyCollection<Guid>>(establishmentIds);
        }
    }

    [Fact]
    public async Task Sin_filtros_devuelve_todos_los_activos_y_no_consulta_la_oferta()
    {
        await using var db = await CreateSeededDbAsync();
        var lookup = new FakeSpecialtyLookup();
        var service = new EstablishmentSearchService(db, lookup);

        var result = await service.SearchAsync(null, null);

        Assert.Equal(6, result.Count);
        Assert.DoesNotContain(result, e => e.Name == "Hospital Demo Regional");
        Assert.Equal(0, lookup.CallCount); // sin especialidad no hace falta preguntar a Professionals
    }

    [Fact]
    public async Task Filtra_por_localidad_y_ordena_por_nombre()
    {
        await using var db = await CreateSeededDbAsync();
        var service = new EstablishmentSearchService(db, new FakeSpecialtyLookup());

        var result = await service.SearchAsync(await LocalityId(db, "Goya"), null);

        Assert.Equal(
            new[] { "Consultorios Demo Plaza", "Sanatorio Demo del Litoral" },
            result.Select(e => e.Name).ToArray());
        Assert.All(result, e => Assert.Equal("Goya", e.LocalityName));
    }

    [Fact]
    public async Task Filtra_por_especialidad_derivada_de_la_oferta_profesional()
    {
        await using var db = await CreateSeededDbAsync();
        var santaLucia = await CenterId(db, "Clínica Demo Santa Lucía");
        var costanera = await CenterId(db, "Centro Médico Demo Costanera");
        var specialtyId = Guid.NewGuid();
        var lookup = new FakeSpecialtyLookup(santaLucia, costanera);
        var service = new EstablishmentSearchService(db, lookup);

        var result = await service.SearchAsync(null, specialtyId);

        Assert.Equal(new[] { santaLucia, costanera }.Order(), result.Select(e => e.Id).Order());
        Assert.Equal(specialtyId, lookup.LastSpecialtyId);
    }

    [Fact]
    public async Task Combina_localidad_y_especialidad_devuelve_solo_la_interseccion()
    {
        await using var db = await CreateSeededDbAsync();
        var santaLucia = await CenterId(db, "Clínica Demo Santa Lucía"); // Corrientes
        var litoral = await CenterId(db, "Sanatorio Demo del Litoral");  // Goya
        var service = new EstablishmentSearchService(db, new FakeSpecialtyLookup(santaLucia, litoral));

        var result = await service.SearchAsync(await LocalityId(db, "Corrientes"), Guid.NewGuid());

        Assert.Equal(santaLucia, Assert.Single(result).Id);
    }

    [Fact]
    public async Task Especialidad_sin_oferta_devuelve_cero_resultados()
    {
        await using var db = await CreateSeededDbAsync();
        var service = new EstablishmentSearchService(db, new FakeSpecialtyLookup()); // nadie la ofrece

        Assert.Empty(await service.SearchAsync(null, Guid.NewGuid()));
    }

    [Fact]
    public async Task Filtros_que_no_coinciden_devuelven_cero_resultados()
    {
        await using var db = await CreateSeededDbAsync();
        var santaLucia = await CenterId(db, "Clínica Demo Santa Lucía"); // Corrientes
        var service = new EstablishmentSearchService(db, new FakeSpecialtyLookup(santaLucia));

        // La especialidad se ofrece en Corrientes, pero se busca en Goya.
        Assert.Empty(await service.SearchAsync(await LocalityId(db, "Goya"), Guid.NewGuid()));
    }

    [Fact]
    public async Task Excluye_establecimientos_inactivos_aunque_tengan_oferta_profesional()
    {
        await using var db = await CreateSeededDbAsync();
        var inactive = await CenterId(db, "Hospital Demo Regional");
        var santaLucia = await CenterId(db, "Clínica Demo Santa Lucía");
        var service = new EstablishmentSearchService(db, new FakeSpecialtyLookup(inactive, santaLucia));

        var result = await service.SearchAsync(null, Guid.NewGuid());

        Assert.Equal(santaLucia, Assert.Single(result).Id);
    }

    [Fact]
    public async Task Excluye_centros_de_localidades_inactivas_aunque_tengan_oferta()
    {
        await using var db = await CreateSeededDbAsync();
        var locality = await db.Localities.SingleAsync(l => l.Name == "Goya");
        var center = await CenterId(db, "Consultorios Demo Plaza");
        locality.IsActive = false;
        await db.SaveChangesAsync();
        var search = new EstablishmentSearchService(db, new FakeSpecialtyLookup(center));

        Assert.DoesNotContain(await search.SearchAsync(null, null), e => e.LocalityId == locality.Id);
        Assert.Empty(await search.SearchAsync(locality.Id, Guid.NewGuid()));
    }

    // ---- Contrato público consumido por Professionals ----

    private static async Task<(ServiceProvider Provider, IDirectorySearchLookup Lookup, DirectoryDbContext Db)>
        CreateLookupAsync()
    {
        // Mismo patrón que DirectoryTests: se registra el módulo y se reemplaza el DbContext por uno en memoria.
        var services = new ServiceCollection();
        services.AddDirectoryModule(null);
        services.AddScoped(_ => CreateDb());
        var provider = services.BuildServiceProvider();
        var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DirectoryDbContext>();
        await new DirectoryDemoDataSeeder(db).SeedAsync();
        return (provider, scope.ServiceProvider.GetRequiredService<IDirectorySearchLookup>(), db);
    }

    [Fact]
    public async Task Lookup_devuelve_solo_establecimientos_activos_y_filtra_por_localidad()
    {
        var (provider, lookup, db) = await CreateLookupAsync();
        await using var providerScope = provider;
        var santaLucia = await db.Establishments.SingleAsync(e => e.Name == "Clínica Demo Santa Lucía");
        var inactive = await CenterId(db, "Hospital Demo Regional");

        var all = await lookup.FindActiveEstablishmentsAsync(
            [santaLucia.Id, inactive, Guid.NewGuid()], null, default);

        var found = Assert.Single(all); // el inactivo y el inexistente no aparecen
        Assert.Equal(santaLucia.Id, found.Id);
        Assert.Equal($"{santaLucia.Phone} · {santaLucia.Email}", found.Contact);
        Assert.Equal("Corrientes", found.Location.Name);

        // Con otra localidad, el mismo establecimiento queda fuera.
        Assert.Empty(await lookup.FindActiveEstablishmentsAsync(
            [santaLucia.Id], await LocalityId(db, "Goya"), default));

        // Lista vacía: no consulta la base.
        Assert.Empty(await lookup.FindActiveEstablishmentsAsync([], null, default));
    }

    [Fact]
    public async Task Lookup_devuelve_solo_especialidades_activas()
    {
        var (provider, lookup, db) = await CreateLookupAsync();
        await using var providerScope = provider;
        var active = await db.Specialties.SingleAsync(s => s.Name == "Cardiología");
        var inactive = await db.Specialties.SingleAsync(s => s.Name == "Nutrición");

        var result = await lookup.FindActiveSpecialtiesAsync([active.Id, inactive.Id], default);

        Assert.Equal("Cardiología", Assert.Single(result).Name);
    }
}
