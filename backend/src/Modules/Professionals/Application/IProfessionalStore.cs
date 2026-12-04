using PuntoMed.Modules.Professionals.Domain;

namespace PuntoMed.Modules.Professionals.Application;

public interface IProfessionalStore
{
    Task<Professional?> FindByIdAsync(Guid id, CancellationToken cancellationToken);
}
