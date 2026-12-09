namespace PuntoMed.Modules.Directory.Application.Contracts;

public interface IProfessionalReferenceNames
{
    Task<ProfessionalReferenceNames> GetAsync(Guid[] specialtyIds, Guid[] establishmentIds,
        CancellationToken cancellationToken);
}

public sealed record ProfessionalReferenceNames(
    IReadOnlyDictionary<Guid, string> Specialties, IReadOnlyDictionary<Guid, string> Establishments);
