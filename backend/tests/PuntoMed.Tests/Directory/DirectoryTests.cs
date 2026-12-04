using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Application;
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
}
