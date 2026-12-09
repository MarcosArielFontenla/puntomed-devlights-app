namespace PuntoMed.Modules.Directory.Application.Contracts;

/// <summary>
///La especialidad de un establecimiento no se guarda en Directory:
/// se deriva de la oferta profesional, que pertenece al módulo Professionals.
///
/// Para evitar un bucle Directory solo declara
/// la interfaz. La implementación vive en la API, igual que
/// IScheduleProfessionalLookup en Scheduling, y es la API quien conecta ambos módulos.
/// </summary>
public interface IEstablishmentSpecialtyLookup
{
    /// <summary>
    /// IDs de los establecimientos donde hay al menos un profesional PUBLICADO y ACTIVO
    /// de la especialidad. Sin repetidos. Solo devuelve IDs: no hay joins entre schemas.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetEstablishmentIdsAsync(
        Guid specialtyId, CancellationToken cancellationToken);
}
