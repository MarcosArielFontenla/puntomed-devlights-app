namespace PuntoMed.Modules.Directory.Domain;

public interface IAdminCatalogEntry
{
    Guid Id { get; }
    bool IsActive { get; set; }
}
