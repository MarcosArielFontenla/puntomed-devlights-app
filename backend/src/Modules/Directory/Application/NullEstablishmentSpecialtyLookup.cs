using PuntoMed.Modules.Directory.Application.Contracts;

namespace PuntoMed.Modules.Directory.Application;

/// <summary>
/// Implementación por defecto del puerto IEstablishmentSpecialtyLookup: "nadie ofrece esa
/// especialidad". Permite que el módulo siempre se pueda resolver aunque la API todavía no haya
/// conectado la oferta de Professionals. Cuando exista el adaptador real, reemplaza a esta clase.
/// </summary>
internal sealed class NullEstablishmentSpecialtyLookup : IEstablishmentSpecialtyLookup
{
    public Task<IReadOnlyCollection<Guid>> GetEstablishmentIdsAsync(
        Guid specialtyId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<Guid>>([]);
}
