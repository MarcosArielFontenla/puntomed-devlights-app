using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Infrastructure;
using PuntoMed.Modules.Professionals.Domain;

namespace PuntoMed.Modules.Professionals.Infrastructure;

/// <summary>
/// Carga datos demo FICTICIOS para Professionals resolviendo referencias reales
/// desde Directory por claves naturales estables.
/// </summary>
public sealed class ProfessionalsDemoDataSeeder(
    ProfessionalsDbContext db,
    DirectoryDbContext directoryDb)
{
    private sealed record DemoProfessionalSeed(
        string Name,
        string Contact,
        string SpecialtyName,
        string EstablishmentName,
        bool AcceptsPrivateCare,
        bool IsPublished,
        string[] CoverageNames);

    private static readonly DemoProfessionalSeed[] DemoProfessionals =
    [
        new(
            "Dra. Sofía Demo",
            "sofia.demo@puntomed.example",
            "Cardiología",
            "Clínica Demo Santa Lucía",
            true,
            true,
            ["IOSCOR", "OSDE", "Swiss Medical"]),
        new(
            "Dr. Martín Ejemplo",
            "martin.ejemplo@puntomed.example",
            "Pediatría",
            "Centro Médico Demo Costanera",
            true,
            true,
            ["IOSCOR", "PAMI"]),
        new(
            "Dra. Laura Borrador",
            "laura.borrador@puntomed.example",
            "Clínica médica",
            "Sanatorio Demo del Litoral",
            false,
            false,
            ["OSDE"]),
    ];

    public async Task SeedAsync(CancellationToken ct = default)
    {
        var specialties = await directoryDb.Specialties
            .AsNoTracking()
            .ToDictionaryAsync(s => s.Name, s => s.Id, ct);

        var establishments = await directoryDb.Establishments
            .AsNoTracking()
            .ToDictionaryAsync(e => e.Name, e => e.Id, ct);

        var coverages = await directoryDb.Coverages
            .AsNoTracking()
            .ToDictionaryAsync(c => c.Name, c => c.Id, ct);

        var existingNames = (await db.Professionals
            .Select(p => p.Name)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in DemoProfessionals)
        {
            if (existingNames.Contains(seed.Name))
            {
                continue;
            }

            if (!specialties.TryGetValue(seed.SpecialtyName, out var specialtyId) ||
                !establishments.TryGetValue(seed.EstablishmentName, out var establishmentId))
            {
                continue;
            }

            var professionalId = Guid.NewGuid();
            var professionalCoverages = seed.CoverageNames
                .Where(coverages.ContainsKey)
                .Select(name => new ProfessionalCoverage(professionalId, coverages[name]))
                .ToList();

            db.Professionals.Add(new Professional
            {
                Id = professionalId,
                UserId = Guid.NewGuid(),
                SpecialtyId = specialtyId,
                EstablishmentId = establishmentId,
                Name = seed.Name,
                Contact = seed.Contact,
                AcceptsPrivateCare = seed.AcceptsPrivateCare,
                IsPublished = seed.IsPublished,
                Coverages = professionalCoverages,
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
