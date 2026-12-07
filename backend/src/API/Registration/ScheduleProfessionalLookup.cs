using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Scheduling.Application;

namespace PuntoMed.API.Registration;

internal sealed class ScheduleProfessionalLookup(IProfessionalStore professionals) : IScheduleProfessionalLookup
{
    public async Task<ScheduleProfessional?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var professional = await professionals.FindByUserIdAsync(userId, cancellationToken);
        return professional is null ? null : new ScheduleProfessional(professional.Id, professional.IsActive);
    }
}
