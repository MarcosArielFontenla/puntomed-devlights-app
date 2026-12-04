using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Application;
using PuntoMed.Modules.Professionals.Domain;

namespace PuntoMed.Modules.Professionals.Infrastructure;

/// <summary>
/// Carga datos demo FICTICIOS para Professionals resolviendo referencias reales
/// desde Directory por claves naturales estables.
/// </summary>
public sealed class ProfessionalsDemoDataSeeder(
    ProfessionalsDbContext db,
    IDirectoryService directory)
{
    private sealed record DemoProfessionalSeed(
        string Name,
        string Contact,
        string SpecialtyName,
        string EstablishmentName,
        (string Name, string Province) Locality,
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
            ("Corrientes", "Corrientes"),
            true,
            true,
            ["IOSCOR", "OSDE", "Swiss Medical"]),
        new(
            "Dr. Martín Ejemplo",
            "martin.ejemplo@puntomed.example",
            "Pediatría",
            "Centro Médico Demo Costanera",
            ("Corrientes", "Corrientes"),
            true,
            true,
            ["IOSCOR", "PAMI"]),
        new(
            "Dra. Laura Borrador",
            "laura.borrador@puntomed.example",
            "Clínica médica",
            "Sanatorio Demo del Litoral",
            ("Goya", "Corrientes"),
            false,
            false,
            ["OSDE"]),
    ];

    public async Task SeedAsync(CancellationToken ct = default)
    {
        var specialties = (await directory.GetSpecialtiesAsync(ct))
            .ToDictionary(s => s.Name, s => s.Id);
        var establishments = (await directory.GetEstablishmentsAsync(ct))
            .ToDictionary(e => (e.Name, e.LocalityName, e.Province), e => e.Id);
        var coverages = (await directory.GetCoveragesAsync(ct))
            .ToDictionary(c => c.Name, c => c.Id);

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
                !establishments.TryGetValue(
                    (seed.EstablishmentName, seed.Locality.Name, seed.Locality.Province), out var establishmentId))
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
