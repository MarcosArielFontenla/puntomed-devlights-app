using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Domain;

namespace PuntoMed.Modules.Directory.Infrastructure;

/// <summary>
/// Carga datos demo FICTICIOS. Se puede ejecutar N veces y no duplica
/// solo inserta lo que todavía no existe.
/// Nunca pisa registros existentes, así que no pierde cambios hechos a mano.
/// Incluye algunos registros inactivos a propósito, para poder comprobar que se excluyen.
/// </summary>
public class DirectoryDemoDataSeeder
{
    private readonly DirectoryDbContext _db;

    public DirectoryDemoDataSeeder(DirectoryDbContext db)
    {
        _db = db;
    }

    // ---- Datos demo (ficticios) ----

    private static readonly (string Name, string Province)[] LocalityData =
    [
        ("Corrientes", "Corrientes"),
        ("Goya", "Corrientes"),
        ("Paso de los Libres", "Corrientes"),
        ("Curuzú Cuatiá", "Corrientes"),
        ("Esquina", "Corrientes"),
        ("Resistencia", "Chaco"),
        ("Posadas", "Misiones"),
    ];

    private static readonly (string Name, bool IsActive)[] SpecialtyData =
    [
        ("Clínica médica", true),
        ("Pediatría", true),
        ("Cardiología", true),
        ("Ginecología", true),
        ("Traumatología", true),
        ("Dermatología", true),
        ("Oftalmología", true),
        ("Odontología", true),
        ("Nutrición", false), // inactiva 
    ];

    private static readonly (string Name, bool IsActive)[] CoverageData =
    [
        ("IOSCOR", true),
        ("PAMI", true),
        ("OSDE", true),
        ("Swiss Medical", true),
        ("Galeno", true),
        ("Obra Social Demo Discontinuada", false), // inactiva 
    ];

    private static readonly (string Name, string Address, string Locality, string Province,
        string Phone, string? Email, bool IsActive)[] EstablishmentData =
    [
        ("Clínica Demo Santa Lucía", "Av. Demo 1234", "Corrientes", "Corrientes",
            "+54 379 000-0001", "contacto@santalucia.puntomed.example", true),
        ("Centro Médico Demo Costanera", "Calle Ficticia 456", "Corrientes", "Corrientes",
            "+54 379 000-0002", "info@costanera.puntomed.example", true),
        ("Sanatorio Demo del Litoral", "Av. Ejemplo 789", "Goya", "Corrientes",
            "+54 3777 00-0003", "turnos@litoral.puntomed.example", true),
        ("Consultorios Demo Plaza", "Calle Muestra 321", "Goya", "Corrientes",
            "+54 3777 00-0004", null, true),
        ("Policlínico Demo Norte", "Av. Imaginaria 100", "Resistencia", "Chaco",
            "+54 362 000-0005", "norte@policlinico.puntomed.example", true),
        ("Centro Demo Misionero", "Calle Inventada 55", "Posadas", "Misiones",
            "+54 376 000-0006", "hola@misionero.puntomed.example", true),
        ("Hospital Demo Regional", "Ruta Demo km 10", "Paso de los Libres", "Corrientes",
            "+54 3772 00-0007", null, false), // inactivo 
    ];

    /// <summary>Carga todo en el orden correcto.</summary>
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedLocalitiesAsync(ct);
        await SeedSpecialtiesAsync(ct);
        await SeedCoveragesAsync(ct);
        await SeedEstablishmentsAsync(ct);
    }

    private async Task SeedLocalitiesAsync(CancellationToken ct)
    {
        // Claves que ya existen en la base
        var existing = (await _db.Localities
                .Select(l => new { l.Name, l.Province })
                .ToListAsync(ct))
            .Select(l => (l.Name, l.Province))
            .ToHashSet();

        // Agregamos solo las que faltan
        foreach (var (name, province) in LocalityData)
        {
            if (!existing.Contains((name, province)))
            {
                _db.Localities.Add(new Locality { Name = name, Province = province, IsActive = true });
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedSpecialtiesAsync(CancellationToken ct)
    {
        var existing = (await _db.Specialties.Select(s => s.Name).ToListAsync(ct)).ToHashSet();

        foreach (var (name, isActive) in SpecialtyData)
        {
            if (!existing.Contains(name))
            {
                _db.Specialties.Add(new Specialty { Name = name, IsActive = isActive });
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedCoveragesAsync(CancellationToken ct)
    {
        var existing = (await _db.Coverages.Select(c => c.Name).ToListAsync(ct)).ToHashSet();

        foreach (var (name, isActive) in CoverageData)
        {
            if (!existing.Contains(name))
            {
                _db.Coverages.Add(new Coverage { Name = name, IsActive = isActive });
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedEstablishmentsAsync(CancellationToken ct)
    {
        // (Nombre, Provincia) -> Id, para resolver la FK de cada establecimiento
        var localityIds = await _db.Localities
            .ToDictionaryAsync(l => (l.Name, l.Province), l => l.Id, ct);

        // Establecimientos existentes: (Nombre, LocalityId)
        var existing = (await _db.Establishments
                .Select(e => new { e.Name, e.LocalityId })
                .ToListAsync(ct))
            .Select(e => (e.Name, e.LocalityId))
            .ToHashSet();

        foreach (var item in EstablishmentData)
        {
            var localityId = localityIds[(item.Locality, item.Province)];

            if (existing.Contains((item.Name, localityId)))
            {
                continue; // ya está cargado: no duplicar
            }

            _db.Establishments.Add(new Establishment
            {
                Name = item.Name,
                Address = item.Address,
                LocalityId = localityId,
                Phone = item.Phone,
                Email = item.Email,
                IsActive = item.IsActive,
            });
        }

        await _db.SaveChangesAsync(ct);
    }
}
