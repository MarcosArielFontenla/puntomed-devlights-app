using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Domain;

namespace PuntoMed.Modules.Professionals.Infrastructure;

/// <summary>
/// Fuente temporal en memoria con datos ficticios mientras no exista ProfessionalsDbContext.
/// </summary>
public sealed class InMemoryProfessionalCatalog : IProfessionalStore
{
    public static readonly Guid PublishedDoctorAId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid PublishedDoctorBId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid UnpublishedDoctorId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly IReadOnlyDictionary<Guid, Professional> _professionals;

    public InMemoryProfessionalCatalog(IEnumerable<Professional> professionals)
    {
        _professionals = professionals.ToDictionary(professional => professional.Id);
    }

    public static InMemoryProfessionalCatalog CreateDefault() => new(CreateDefaultSeed());

    public Task<Professional?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_professionals.GetValueOrDefault(id));
    }

    private static IReadOnlyList<Professional> CreateDefaultSeed() =>
    [
        new()
        {
            Id = PublishedDoctorAId,
            UserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"),
            SpecialtyId = FallbackProfessionalDirectoryLookup.ClinicaMedicaSpecialtyId,
            EstablishmentId = FallbackProfessionalDirectoryLookup.CentroNorteEstablishmentId,
            Name = "Dra. Prueba A",
            Contact = "dra.prueba.a@puntomed.test · +54 379 400-0101",
            AcceptsPrivateCare = true,
            IsPublished = true,
            Coverages =
            [
                new(PublishedDoctorAId, FallbackProfessionalDirectoryLookup.OsdeCoverageId),
                new(PublishedDoctorAId, FallbackProfessionalDirectoryLookup.IoscorCoverageId),
            ],
        },
        new()
        {
            Id = PublishedDoctorBId,
            UserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"),
            SpecialtyId = FallbackProfessionalDirectoryLookup.PediatriaSpecialtyId,
            EstablishmentId = FallbackProfessionalDirectoryLookup.ConsultoriosSurEstablishmentId,
            Name = "Dr. Prueba B",
            Contact = "dr.prueba.b@puntomed.test · +54 379 400-0202",
            AcceptsPrivateCare = false,
            IsPublished = true,
            Coverages =
            [
                new(PublishedDoctorBId, FallbackProfessionalDirectoryLookup.IoscorCoverageId),
            ],
        },
        new()
        {
            Id = UnpublishedDoctorId,
            UserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3"),
            SpecialtyId = FallbackProfessionalDirectoryLookup.ClinicaMedicaSpecialtyId,
            EstablishmentId = FallbackProfessionalDirectoryLookup.CentroNorteEstablishmentId,
            Name = "Dra. Inactiva Prueba",
            Contact = "inactiva@puntomed.test",
            AcceptsPrivateCare = true,
            IsPublished = false,
            Coverages = [],
        },
    ];
}
