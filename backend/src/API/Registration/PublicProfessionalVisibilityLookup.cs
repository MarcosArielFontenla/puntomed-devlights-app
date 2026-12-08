using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Scheduling.Application;

namespace PuntoMed.API.Registration;

internal sealed class PublicProfessionalVisibilityLookup(PublicProfessionalProfileService profiles)
    : IPublicProfessionalVisibilityLookup
{
    public async Task<bool> IsPubliclyAvailableAsync(Guid professionalId, CancellationToken cancellationToken = default)
        => await profiles.GetByIdAsync(professionalId, cancellationToken) is not null;
}
