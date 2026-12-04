namespace PuntoMed.Modules.Identity.Domain;

public static class IdentityRoles
{
    public const string Patient = "Patient";
    public const string Professional = "Professional";
    public const string Admin = "Admin";

    public static bool IsSupported(string? role) => role is Patient or Professional or Admin;
}
