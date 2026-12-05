using PuntoMed.Modules.Professionals.Domain;

namespace PuntoMed.Modules.Professionals.Application;

public interface IProfessionalStore
{
    Task<Professional?> FindByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Professional?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);
    Task UpdateOwnProfileAsync(
        Professional professional,
        IReadOnlyCollection<Guid> coverageIds,
        CancellationToken cancellationToken);
}
