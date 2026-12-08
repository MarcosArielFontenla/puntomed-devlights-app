namespace PuntoMed.Modules.Scheduling.Application;

public interface IPublicProfessionalVisibilityLookup
{
    Task<bool> IsPubliclyAvailableAsync(Guid professionalId, CancellationToken cancellationToken = default);
}
