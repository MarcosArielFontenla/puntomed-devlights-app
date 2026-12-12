using Microsoft.EntityFrameworkCore;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Professionals.Domain;
using PuntoMed.Modules.Professionals.Infrastructure;

namespace PuntoMed.Modules.Professionals.Application;

public sealed record ProfessionalSearchResult(Guid Id, string Name, bool AcceptsPrivateCare,
    CatalogItem Specialty, EstablishmentDetails Establishment, IReadOnlyList<CatalogItem> Coverages);

public sealed class PublicProfessionalSearch(ProfessionalsDbContext db, IDirectorySearchLookup directory)
{
    private IQueryable<Professional> VisibleProfiles => db.Professionals.AsNoTracking()
        .Where(p => p.IsActive && p.IsPublished);

    public async Task<IReadOnlyCollection<Guid>> FindEstablishmentsAsync(Guid specialtyId, CancellationToken ct)
    {
        if ((await directory.FindActiveSpecialtiesAsync([specialtyId], ct)).Count == 0) return [];
        return await VisibleProfiles.Where(p => p.SpecialtyId == specialtyId)
            .Select(p => p.EstablishmentId).Distinct().ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ProfessionalSearchResult>> SearchAsync(
        Guid? localityId, Guid? specialtyId, Guid? coverageId = null, CancellationToken ct = default, Guid? establishmentId = null)
    {
        if (coverageId.HasValue && !await directory.IsCoverageActiveAsync(coverageId.Value, ct))
        {
            return [];
        }

        var query = VisibleProfiles;
        if (establishmentId.HasValue) query = query.Where(p => p.EstablishmentId == establishmentId.Value);
        if (specialtyId.HasValue) query = query.Where(p => p.SpecialtyId == specialtyId.Value);
        if (coverageId.HasValue) query = query.Where(p => p.Coverages.Any(c => c.CoverageId == coverageId.Value));
        var profiles = await query.OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.AcceptsPrivateCare,
                p.EstablishmentId,
                p.SpecialtyId,
                CoverageIds = p.Coverages.Select(c => c.CoverageId).ToList()
            }).ToListAsync(ct);
        var centers = await directory.FindActiveEstablishmentsAsync(
            profiles.Select(p => p.EstablishmentId).Distinct().ToArray(), localityId, ct);
        var specialties = await directory.FindActiveSpecialtiesAsync(
            profiles.Select(p => p.SpecialtyId).Distinct().ToArray(), ct);
        var activeCoverages = (await directory.FindActiveCoveragesAsync(
            profiles.SelectMany(p => p.CoverageIds).Distinct().ToArray(), ct))
            .ToDictionary(c => c.Id);
        return (from p in profiles
                join center in centers on p.EstablishmentId equals center.Id
                join specialty in specialties on p.SpecialtyId equals specialty.Id
                let coverages = p.CoverageIds
                    .Distinct()
                    .Where(activeCoverages.ContainsKey)
                    .Select(id => activeCoverages[id])
                    .OrderBy(c => c.Name)
                    .ToArray()
                select new ProfessionalSearchResult(p.Id, p.Name, p.AcceptsPrivateCare, specialty, center, coverages)).ToList();
    }
}
