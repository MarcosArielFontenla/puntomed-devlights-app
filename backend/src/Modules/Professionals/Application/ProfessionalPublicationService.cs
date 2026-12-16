using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Professionals.Domain;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Professionals.Infrastructure;

namespace PuntoMed.Modules.Professionals.Application;

public sealed record AdminProfessionalReference(Guid Id, string? Name);
public sealed record AdminProfessionalSummary(Guid Id, string Name, bool IsActive, bool IsPublished,
    AdminProfessionalReference Specialty, AdminProfessionalReference Establishment,
    string? RegistrationNumber = null, string? Jurisdiction = null);

public enum PublicationResult { Saved, NotFound, InactiveProfile, InvalidDirectoryReferences, InvalidCareOptions }

public sealed class ProfessionalPublicationService(ProfessionalsDbContext db,
    IProfessionalReferenceNames referenceNames, IProfessionalDirectoryLookup directory)
{
    public async Task<IReadOnlyList<AdminProfessionalSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var profiles = await db.Professionals.OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new { p.Id, p.Name, p.RegistrationNumber, p.Jurisdiction, p.IsActive, p.IsPublished, p.SpecialtyId, p.EstablishmentId })
            .ToListAsync(cancellationToken);
        if (profiles.Count == 0) return [];

        var names = await referenceNames.GetAsync(profiles.Select(p => p.SpecialtyId).Distinct().ToArray(),
            profiles.Select(p => p.EstablishmentId).Distinct().ToArray(), cancellationToken);
        return profiles.Select(p => new AdminProfessionalSummary(p.Id, p.Name, p.IsActive, p.IsPublished,
            new(p.SpecialtyId, names.Specialties.GetValueOrDefault(p.SpecialtyId)),
            new(p.EstablishmentId, names.Establishments.GetValueOrDefault(p.EstablishmentId)), p.RegistrationNumber, p.Jurisdiction)).ToArray();
    }

    public async Task<AdminProfessionalSummary> AddDraftAsync(Guid userId, string name, string contact,
        ProfessionalDirectoryData references, bool acceptsPrivateCare, string registrationNumber, string jurisdiction, CancellationToken ct)
    {
        var profile = new Professional
        {
            Id = Guid.NewGuid(), UserId = userId, Name = name, Contact = contact,
            SpecialtyId = references.Specialty.Id, EstablishmentId = references.Establishment.Id,
            IsActive = true, IsPublished = false, AcceptsPrivateCare = acceptsPrivateCare
        };
        profile.SetRegistration(registrationNumber, jurisdiction);
        foreach (var coverage in references.Coverages)
            profile.Coverages.Add(new ProfessionalCoverage(profile.Id, coverage.Id));
        db.Professionals.Add(profile);
        await db.SaveChangesAsync(ct);
        return new(profile.Id, profile.Name, profile.IsActive, profile.IsPublished,
            new(profile.SpecialtyId, references.Specialty.Name),
            new(profile.EstablishmentId, references.Establishment.Name), profile.RegistrationNumber, profile.Jurisdiction);
    }

    public async Task<bool> UpdateRegistrationAsync(Guid id, string number, string jurisdiction, CancellationToken ct)
    {
        var profile = await db.Professionals.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (profile is null) return false;
        profile.SetRegistration(number, jurisdiction);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PublicationResult> SetPublishedAsync(Guid id, bool publish, CancellationToken cancellationToken)
    {
        var profile = await db.Professionals.Include(p => p.Coverages)
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (profile is null) return PublicationResult.NotFound;

        if (publish)
        {
            if (!profile.IsActive) return PublicationResult.InactiveProfile;
            var coverageIds = profile.Coverages.Select(c => c.CoverageId).ToArray();
            if (coverageIds.Length == 0 && !profile.AcceptsPrivateCare) return PublicationResult.InvalidCareOptions;

            var activeReferences = await directory.FindAsync(profile.SpecialtyId, profile.EstablishmentId,
                coverageIds, cancellationToken);
            if (activeReferences is null) return PublicationResult.InvalidDirectoryReferences;
            if (!coverageIds.ToHashSet().SetEquals(activeReferences.Coverages.Select(c => c.Id)))
                return PublicationResult.InvalidCareOptions;
        }

        profile.SetPublished(publish);
        await db.SaveChangesAsync(cancellationToken);
        return PublicationResult.Saved;
    }
}
