namespace PuntoMed.Modules.Identity.Infrastructure.Provisioning;

public sealed class IdentityProvisioningOptions
{
    public DemoAccountOptions? Patient { get; init; }
    public DemoAccountOptions? Professional { get; init; }
    public DemoAccountOptions? Admin { get; init; }
}

public sealed class DemoAccountOptions
{
    public string? DisplayName { get; init; }
    public string? Email { get; init; }
    public string? Password { get; init; }
}
