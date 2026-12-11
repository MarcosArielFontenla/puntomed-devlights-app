using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoMed.Modules.Directory.Domain;
using PuntoMed.Modules.Directory.Infrastructure;

namespace PuntoMed.Modules.Directory.Application;

public sealed record AdminCatalogItem(Guid Id, string Name, bool IsActive);
public sealed record AdminLocality(Guid Id, string Name, string Province, bool IsActive);
public sealed record AdminEstablishment(Guid Id, string Name, string Address, string Phone, string? Email, Guid LocalityId, bool IsActive,
    bool HasEmergency24h);
public sealed record AdminDirectorySnapshot(IReadOnlyList<AdminCatalogItem> Specialties, IReadOnlyList<AdminCatalogItem> Coverages,
    IReadOnlyList<AdminLocality> Localities, IReadOnlyList<AdminEstablishment> Establishments);

public sealed record NamedCatalogInput([Required, MaxLength(100)] string Name);
public sealed record LocalityInput([Required, MaxLength(100)] string Name, [Required, MaxLength(100)] string Province);
public sealed record EstablishmentInput([Required, MaxLength(200)] string Name, [Required, MaxLength(250)] string Address,
    [Required, MaxLength(40)] string Phone, [MaxLength(150), EmailAddress] string? Email, Guid LocalityId,
    // null = no modificar el indicador (clientes que no lo envían no lo pisan)
    bool? HasEmergency24h = null);

public enum CatalogWriteStatus { Saved, Missing, Duplicate, InvalidLocality }
public sealed record CatalogWriteResult(CatalogWriteStatus Status, Guid? Id = null);

public sealed class AdminDirectoryService(DirectoryDbContext db)
{
    public async Task<AdminDirectorySnapshot> ListAsync(CancellationToken ct) => new(
        await db.Specialties.AsNoTracking().OrderBy(x => x.Name).Select(x => new AdminCatalogItem(x.Id, x.Name, x.IsActive)).ToListAsync(ct),
        await db.Coverages.AsNoTracking().OrderBy(x => x.Name).Select(x => new AdminCatalogItem(x.Id, x.Name, x.IsActive)).ToListAsync(ct),
        await db.Localities.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Province)
            .Select(x => new AdminLocality(x.Id, x.Name, x.Province, x.IsActive)).ToListAsync(ct),
        await db.Establishments.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Select(x => new AdminEstablishment(x.Id, x.Name, x.Address, x.Phone, x.Email, x.LocalityId, x.IsActive, x.HasEmergency24h)).ToListAsync(ct));

    public Task<CatalogWriteResult> SaveSpecialtyAsync(Guid? id, NamedCatalogInput input, CancellationToken ct) =>
        SaveAsync(db.Specialties, id, entry => entry.Name = input.Name.Trim(), ct);

    public Task<CatalogWriteResult> SaveCoverageAsync(Guid? id, NamedCatalogInput input, CancellationToken ct) =>
        SaveAsync(db.Coverages, id, entry => entry.Name = input.Name.Trim(), ct);

    public Task<CatalogWriteResult> SaveLocalityAsync(Guid? id, LocalityInput input, CancellationToken ct) =>
        SaveAsync(db.Localities, id, entry =>
        {
            entry.Name = input.Name.Trim();
            entry.Province = input.Province.Trim();
        }, ct);

    public async Task<CatalogWriteResult> SaveEstablishmentAsync(Guid? id, EstablishmentInput input, CancellationToken ct)
    {
        if (!await db.Localities.AnyAsync(l => l.Id == input.LocalityId && l.IsActive, ct))
            return new(CatalogWriteStatus.InvalidLocality);

        return await SaveAsync(db.Establishments, id, entry =>
        {
            var address = input.Address.Trim();
            if (entry.Address != address || entry.LocalityId != input.LocalityId)
            {
                entry.Latitude = null;
                entry.Longitude = null;
            }

            entry.Name = input.Name.Trim();
            entry.Address = address;
            entry.Phone = input.Phone.Trim();
            entry.Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();
            entry.LocalityId = input.LocalityId;
            if (input.HasEmergency24h is { } declaresEmergency) entry.HasEmergency24h = declaresEmergency;
        }, ct);
    }

    public async Task<CatalogWriteResult> SetActiveAsync(string catalog, Guid id, bool active, CancellationToken ct)
    {
        IAdminCatalogEntry? entry = catalog switch
        {
            "specialties" => await db.Specialties.FindAsync([id], ct),
            "localities" => await db.Localities.FindAsync([id], ct),
            "coverages" => await db.Coverages.FindAsync([id], ct),
            "establishments" => await db.Establishments.FindAsync([id], ct),
            _ => null
        };
        if (entry is null) return new(CatalogWriteStatus.Missing);
        if (active && entry is Establishment center && !await db.Localities.AnyAsync(l => l.Id == center.LocalityId && l.IsActive, ct))
            return new(CatalogWriteStatus.InvalidLocality);

        entry.IsActive = active;
        await db.SaveChangesAsync(ct);
        return new(CatalogWriteStatus.Saved, id);
    }

    private async Task<CatalogWriteResult> SaveAsync<T>(DbSet<T> set, Guid? id, Action<T> edit, CancellationToken ct)
        where T : class, IAdminCatalogEntry, new()
    {
        var entry = id.HasValue ? await set.FindAsync([id.Value], ct) : set.Add(new T()).Entity;
        if (entry is null) return new(CatalogWriteStatus.Missing);
        edit(entry);
        try
        {
            await db.SaveChangesAsync(ct);
            return new(CatalogWriteStatus.Saved, entry.Id);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new(CatalogWriteStatus.Duplicate);
        }
    }
}
