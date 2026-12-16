using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Directory.Application;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Directory.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Directory;

public class DirectoryTests
{
    // InMemory no aplica los índices únicos; la idempotencia se prueba
    // porque el seeder consulta antes de insertar.
    private static DirectoryDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<DirectoryDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new DirectoryDbContext(options);
    }

    [Fact]
    public async Task Seeder_ejecutado_dos_veces_no_duplica_datos()
    {
        await using var db = CreateDb();
        var seeder = new DirectoryDemoDataSeeder(db);

        await seeder.SeedAsync();
        var localities = await db.Localities.CountAsync();
        var specialties = await db.Specialties.CountAsync();
        var coverages = await db.Coverages.CountAsync();
        var establishments = await db.Establishments.CountAsync();

        await seeder.SeedAsync(); // segunda carga

        Assert.True(establishments > 0);
        Assert.Equal(localities, await db.Localities.CountAsync());
        Assert.Equal(specialties, await db.Specialties.CountAsync());
        Assert.Equal(coverages, await db.Coverages.CountAsync());
        Assert.Equal(establishments, await db.Establishments.CountAsync());
    }

    [Fact]
    public async Task Detalle_de_establecimiento_activo_incluye_direccion_localidad_y_contacto()
    {
        await using var db = CreateDb();
        await new DirectoryDemoDataSeeder(db).SeedAsync();
        var service = new DirectoryService(db);

        var id = (await db.Establishments.SingleAsync(e => e.Name == "Clínica Demo Santa Lucía")).Id;

        var dto = await service.GetEstablishmentAsync(id);

        Assert.NotNull(dto);
        Assert.False(string.IsNullOrWhiteSpace(dto.Address));
        Assert.Equal("Corrientes", dto.LocalityName);
        Assert.False(string.IsNullOrWhiteSpace(dto.Phone));
        Assert.Equal(-27.4708, dto.Latitude);
        Assert.Equal(-58.8335, dto.Longitude);
    }

    [Fact]
    public async Task Centros_sin_coordenadas_siguen_en_el_catalogo_y_una_nueva_direccion_limpia_la_ubicacion()
    {
        await using var db = CreateDb();
        await new DirectoryDemoDataSeeder(db).SeedAsync();
        var directory = new DirectoryService(db);
        var admin = new AdminDirectoryService(db);
        var centers = await directory.GetEstablishmentsAsync();
        var plaza = Assert.Single(centers, c => c.Name == "Consultorios Demo Plaza");
        Assert.Equal(-29.1365, plaza.Latitude);
        Assert.Equal(-59.2503, plaza.Longitude);

        var santaLucia = Assert.Single(centers, c => c.Name == "Clínica Demo Santa Lucía");
        var input = new EstablishmentInput(santaLucia.Name, santaLucia.Address, santaLucia.Phone, santaLucia.Email,
            santaLucia.LocalityId, false);
        Assert.Equal(CatalogWriteStatus.Saved, (await admin.SaveEstablishmentAsync(santaLucia.Id, input, default)).Status);
        Assert.Equal(santaLucia.Latitude, (await directory.GetEstablishmentAsync(santaLucia.Id))!.Latitude);

        var moved = input with { Address = "Otra dirección ficticia" };
        Assert.Equal(CatalogWriteStatus.Saved, (await admin.SaveEstablishmentAsync(santaLucia.Id, moved, default)).Status);
        var updated = await directory.GetEstablishmentAsync(santaLucia.Id);
        Assert.NotNull(updated);
        Assert.Equal(moved.Address, updated.Address);
        Assert.Null(updated.Latitude);
        Assert.Null(updated.Longitude);
        Assert.Contains(await directory.GetEstablishmentsAsync(),
            c => c.Id == santaLucia.Id && c.Latitude is null && c.Longitude is null);
    }

    [Fact]
    public async Task Registros_inactivos_se_excluyen_de_listados_y_catalogos()
    {
        await using var db = CreateDb();
        await new DirectoryDemoDataSeeder(db).SeedAsync();
        var service = new DirectoryService(db);

        var establishments = await service.GetEstablishmentsAsync();
        var specialties = await service.GetSpecialtiesAsync();
        var coverages = await service.GetCoveragesAsync();

        Assert.DoesNotContain(establishments, e => e.Name == "Hospital Demo Regional");
        Assert.DoesNotContain(specialties, s => s.Name == "Nutrición");
        Assert.DoesNotContain(coverages, c => c.Name == "Obra Social Demo Discontinuada");
    }

    [Fact]
    public async Task Detalle_de_establecimiento_inactivo_devuelve_null()
    {
        await using var db = CreateDb();
        await new DirectoryDemoDataSeeder(db).SeedAsync();
        var service = new DirectoryService(db);

        var inactiveId = (await db.Establishments.SingleAsync(e => e.Name == "Hospital Demo Regional")).Id;

        Assert.Null(await service.GetEstablishmentAsync(inactiveId));
    }

    [Fact]
    public async Task Lookup_registrado_resuelve_catalogos_activos_y_filtra_coberturas()
    {
        var services = new ServiceCollection();
        services.AddDirectoryModule(null);
        services.AddScoped(_ => CreateDb());
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DirectoryDbContext>();
        var lookup = scope.ServiceProvider.GetRequiredService<IProfessionalDirectoryLookup>();
        await new DirectoryDemoDataSeeder(db).SeedAsync();

        var specialty = await db.Specialties.FirstAsync(s => s.IsActive);
        var center = await db.Establishments.FirstAsync(e => e.IsActive && e.Email != null);
        var active = await db.Coverages.FirstAsync(c => c.IsActive);
        var inactive = await db.Coverages.FirstAsync(c => !c.IsActive);

        var result = await lookup.FindAsync(
            specialty.Id, center.Id, [active.Id, active.Id, inactive.Id, Guid.NewGuid()], default);

        Assert.NotNull(result);
        Assert.Equal(specialty.Id, result.Specialty.Id);
        Assert.Equal(center.LocalityId, result.Establishment.Location.Id);
        Assert.Equal(center.Address, result.Establishment.Address);
        Assert.Equal($"{center.Phone} · {center.Email}", result.Establishment.Contact);
        Assert.Equal(active.Id, Assert.Single(result.Coverages).Id);

        Assert.Empty((await lookup.FindAsync(specialty.Id, center.Id, [], default))!.Coverages);
        Assert.Null(await lookup.FindAsync(specialty.Id, Guid.NewGuid(), [], default));
        specialty.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null(await lookup.FindAsync(specialty.Id, center.Id, [], default));
        specialty.IsActive = true;
        center.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null(await lookup.FindAsync(specialty.Id, center.Id, [], default));
    }
}
