using PuntoMed.Modules.Directory.Application.Contracts;

namespace PuntoMed.Modules.Professionals.Infrastructure;

/// <summary>
/// Doble temporal en memoria de IProfessionalDirectoryLookup para desarrollo local
/// mientras Directory (#3) está pendiente.
/// TODO: Remover junto con su TryAddScoped cuando Directory (#3) registre la implementación real.
/// </summary>
public sealed class FallbackProfessionalDirectoryLookup : IProfessionalDirectoryLookup
{
    public static readonly Guid ClinicaMedicaSpecialtyId = Guid.Parse("44444444-4444-4444-4444-444444444441");
    public static readonly Guid PediatriaSpecialtyId = Guid.Parse("44444444-4444-4444-4444-444444444442");

    public static readonly Guid CentroNorteEstablishmentId = Guid.Parse("55555555-5555-5555-5555-555555555551");
    public static readonly Guid ConsultoriosSurEstablishmentId = Guid.Parse("55555555-5555-5555-5555-555555555552");

    public static readonly Guid CorrientesCapitalLocationId = Guid.Parse("66666666-6666-6666-6666-666666666661");

    public static readonly Guid OsdeCoverageId = Guid.Parse("77777777-7777-7777-7777-777777777771");
    public static readonly Guid IoscorCoverageId = Guid.Parse("77777777-7777-7777-7777-777777777772");

    private static readonly IReadOnlyDictionary<Guid, CatalogItem> Specialties = new Dictionary<Guid, CatalogItem>
    {
        [ClinicaMedicaSpecialtyId] = new(ClinicaMedicaSpecialtyId, "Clínica Médica"),
        [PediatriaSpecialtyId] = new(PediatriaSpecialtyId, "Pediatría"),
    };

    private static readonly IReadOnlyDictionary<Guid, EstablishmentDetails> Establishments = new Dictionary<Guid, EstablishmentDetails>
    {
        [CentroNorteEstablishmentId] = new(
            CentroNorteEstablishmentId,
            "Centro Médico Norte (Demo)",
            "Av. Ficticia 123",
            "+54 379 400-1000",
            new CatalogItem(CorrientesCapitalLocationId, "Corrientes Capital"),
            "Corrientes"),
        [ConsultoriosSurEstablishmentId] = new(
            ConsultoriosSurEstablishmentId,
            "Consultorios del Sur (Demo)",
            "Calle Demo 456",
            "+54 379 400-2000",
            new CatalogItem(CorrientesCapitalLocationId, "Corrientes Capital"),
            "Corrientes"),
    };

    private static readonly IReadOnlyDictionary<Guid, CatalogItem> Coverages = new Dictionary<Guid, CatalogItem>
    {
        [OsdeCoverageId] = new(OsdeCoverageId, "OSDE (Demo)"),
        [IoscorCoverageId] = new(IoscorCoverageId, "IOSCOR (Demo)"),
    };

    public Task<ProfessionalDirectoryData?> FindAsync(
        Guid specialtyId,
        Guid establishmentId,
        IReadOnlyCollection<Guid> coverageIds,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!Specialties.TryGetValue(specialtyId, out var specialty) ||
            !Establishments.TryGetValue(establishmentId, out var establishment))
        {
            return Task.FromResult<ProfessionalDirectoryData?>(null);
        }

        var matchedCoverages = coverageIds
            .Select(id => Coverages.GetValueOrDefault(id))
            .Where(item => item is not null)
            .Cast<CatalogItem>()
            .ToArray();

        return Task.FromResult<ProfessionalDirectoryData?>(
            new ProfessionalDirectoryData(specialty, establishment, matchedCoverages));
    }
}
