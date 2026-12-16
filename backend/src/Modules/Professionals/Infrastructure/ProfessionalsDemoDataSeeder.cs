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

    // Identificadores reservados para el conjunto opcional de demostración.
    private static readonly (Guid Id, string Name, string Specialty)[] Showcase =
    [
        (Guid.Parse("ded00000-0000-4000-8000-000000000001"), "Ana Demo", "Clínica médica"),
        (Guid.Parse("ded00000-0000-4000-8000-000000000002"), "Pedro Demo", "Traumatología"),
        (Guid.Parse("ded00000-0000-4000-8000-000000000003"), "Marina Demo", "Ginecología"),
        (Guid.Parse("ded00000-0000-4000-8000-000000000004"), "Víctor Demo", "Dermatología"),
        (Guid.Parse("ded00000-0000-4000-8000-000000000005"), "Luz Demo", "Oftalmología"),
        (Guid.Parse("ded00000-0000-4000-8000-000000000006"), "Inés Demo", "Odontología"),
        (Guid.Parse("ded00000-0000-4000-8000-000000000007"), "Luis Demo", "Pediatría"),
    ];

    public async Task<Guid[]> SeedShowcaseAsync(CancellationToken ct)
    {
        var specialties = (await directory.GetSpecialtiesAsync(ct)).ToDictionary(s => s.Name);
        var center = (await directory.GetEstablishmentsAsync(ct))
            .Single(e => e.Name == "Clínica Demo Santa Lucía" && e.LocalityName == "Corrientes");
        var ids = Showcase.Select(x => x.Id).ToArray();
        var existing = await db.Professionals.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(ct);
        foreach (var (id, name, specialty) in Showcase)
        {
            if (existing.Any(p => p.Id == id)) continue;
            db.Professionals.Add(new Professional
            {
                Id = id, UserId = Guid.NewGuid(), Name = name, Contact = $"{id:N}@puntomed.example",
                SpecialtyId = specialties[specialty].Id, EstablishmentId = center.Id,
                AcceptsPrivateCare = true, IsPublished = true
            });
        }
        await db.SaveChangesAsync(ct);
        return ids[..^1]; // Luis permanece sin horario inicial.
    }

    public async Task SeedAsync(CancellationToken ct = default) => await SeedProfilesAsync(null, ct);

    public async Task<Guid> SeedLinkedDemoAsync(Guid userId, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        return await SeedProfilesAsync(userId, ct)
            ?? throw new InvalidOperationException("No se pudo crear el perfil demo vinculado. Revisá sus referencias de Directory.");
    }

    private async Task<Guid?> SeedProfilesAsync(Guid? demoUserId, CancellationToken ct)
    {
        var specialties = (await directory.GetSpecialtiesAsync(ct))
            .ToDictionary(s => s.Name, s => s.Id);
        var establishments = (await directory.GetEstablishmentsAsync(ct))
            .ToDictionary(e => (e.Name, e.LocalityName, e.Province), e => e.Id);
        var coverages = (await directory.GetCoveragesAsync(ct))
            .ToDictionary(c => c.Name, c => c.Id);

        var existing = await db.Professionals.AsNoTracking().Select(p => new { p.Name, p.Id, p.UserId }).ToListAsync(ct);
        var existingNames = existing.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var demoName = DemoProfessionals[0].Name;
        Guid? linkedProfileId = null;
        if (demoUserId.HasValue)
        {
            var named = existing.Where(p => string.Equals(p.Name, demoName, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (named.Length > 1 || named.Any(p => p.UserId != demoUserId.Value) ||
                existing.Any(p => p.UserId == demoUserId.Value && !string.Equals(p.Name, demoName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("El vínculo del profesional demo es incompatible. Revisalo antes de reintentar.");
            linkedProfileId = named.SingleOrDefault()?.Id;
        }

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
            var isLinkedDemo = demoUserId.HasValue && seed.Name == demoName;
            if (isLinkedDemo) linkedProfileId = professionalId;
            var professionalCoverages = seed.CoverageNames
                .Where(coverages.ContainsKey)
                .Select(name => new ProfessionalCoverage(professionalId, coverages[name]))
                .ToList();

            db.Professionals.Add(new Professional
            {
                Id = professionalId,
                UserId = isLinkedDemo ? demoUserId!.Value : Guid.NewGuid(),
                SpecialtyId = specialtyId,
                EstablishmentId = establishmentId,
                Name = seed.Name,
                Contact = seed.Contact,
                AcceptsPrivateCare = seed.AcceptsPrivateCare,
                IsPublished = seed.IsPublished,
                Coverages = professionalCoverages,
            });
        }

        if (demoUserId.HasValue && !linkedProfileId.HasValue) return null;
        await db.SaveChangesAsync(ct);
        return linkedProfileId;
    }
}
