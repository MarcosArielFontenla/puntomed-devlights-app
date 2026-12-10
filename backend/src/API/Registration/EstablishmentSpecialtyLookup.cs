using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Professionals.Application;

namespace PuntoMed.API.Registration;

internal sealed class EstablishmentSpecialtyLookup(PublicProfessionalSearch professionals) : IEstablishmentSpecialtyLookup
{
    public Task<IReadOnlyCollection<Guid>> GetEstablishmentIdsAsync(Guid specialtyId, CancellationToken ct) =>
        professionals.FindEstablishmentsAsync(specialtyId, ct);
}
