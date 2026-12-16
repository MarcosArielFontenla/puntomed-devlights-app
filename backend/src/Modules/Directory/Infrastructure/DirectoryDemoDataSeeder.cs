using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Domain;

namespace PuntoMed.Modules.Directory.Infrastructure;

/// <summary>
/// Inicializa con datos ficticios solo los directorios vacíos y respeta los datos ya administrados.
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

    // HasEmergency24h: guardia de 24 hs DECLARADA. El hospital inactivo también la
    // declara a propósito, para comprobar que un establecimiento inactivo nunca aparece en el filtro.
    private static readonly (string Name, string Address, string Locality, string Province,
        string Phone, string? Email, bool IsActive, bool HasEmergency24h,
        (double Latitude, double Longitude)? Coordinates)[] EstablishmentData =
    [
        ("Clínica Demo Santa Lucía", "Av. Demo 1234", "Corrientes", "Corrientes",
            "+54 379 000-0001", "contacto@santalucia.puntomed.example", true, true, (-27.4708, -58.8335)),
        ("Centro Médico Demo Costanera", "Calle Ficticia 456", "Corrientes", "Corrientes",
            "+54 379 000-0002", "info@costanera.puntomed.example", true, false, (-27.4647, -58.8275)),
        ("Sanatorio Demo del Litoral", "Av. Ejemplo 789", "Goya", "Corrientes",
            "+54 3777 00-0003", "turnos@litoral.puntomed.example", true, true, (-29.1440, -59.2619)),
        ("Consultorios Demo Plaza", "Calle Muestra 321", "Goya", "Corrientes",
            "+54 3777 00-0004", null, true, false, (-29.1365, -59.2503)),
        ("Policlínico Demo Norte", "Av. Imaginaria 100", "Resistencia", "Chaco",
            "+54 362 000-0005", "norte@policlinico.puntomed.example", true, true, (-27.4449, -58.9783)),
        ("Centro Demo Misionero", "Calle Inventada 55", "Posadas", "Misiones",
            "+54 376 000-0006", "hola@misionero.puntomed.example", true, false, (-27.3755, -55.9078)),
        ("Hospital Demo Regional", "Ruta Demo km 10", "Paso de los Libres", "Corrientes",
            "+54 3772 00-0007", null, false, true, null), // inactivo
    ];

    /// <summary>
    /// Carga todo en el orden correcto.
    /// </summary>
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(ct) : null;
        if (_db.Database.IsNpgsql())
        {
            // Dos arranques simultáneos deben compartir un único bootstrap.
            await _db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(413821, 13)", ct);
        }
        if (await _db.Localities.AnyAsync(ct) || await _db.Specialties.AnyAsync(ct) ||
            await _db.Coverages.AnyAsync(ct) || await _db.Establishments.AnyAsync(ct)) return;

        var localities = LocalityData.ToDictionary(key => key,
            key => new Locality { Name = key.Name, Province = key.Province, IsActive = true });
        _db.Localities.AddRange(localities.Values);
        _db.Specialties.AddRange(SpecialtyData.Select(x => new Specialty { Name = x.Name, IsActive = x.IsActive }));
        _db.Coverages.AddRange(CoverageData.Select(x => new Coverage { Name = x.Name, IsActive = x.IsActive }));
        _db.Establishments.AddRange(EstablishmentData.Select(item => new Establishment
        {
            Name = item.Name,
            Address = item.Address,
            Locality = localities[(item.Locality, item.Province)],
            Phone = item.Phone,
            Email = item.Email,
            IsActive = item.IsActive,
            HasEmergency24h = item.HasEmergency24h,
            Latitude = item.Coordinates?.Latitude,
            Longitude = item.Coordinates?.Longitude,
        }));

        await _db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
    }
}
