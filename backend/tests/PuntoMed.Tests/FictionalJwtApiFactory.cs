using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace PuntoMed.Tests;

public sealed class FictionalJwtApiFactory : WebApplicationFactory<Program>
{
    internal const string Issuer = "PuntoMed.Tests";
    internal const string Audience = "PuntoMed.Tests.API";
    internal byte[] SigningKey { get; } = RandomNumberGenerator.GetBytes(64);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = Issuer,
                ["Jwt:Audience"] = Audience,
                ["Jwt:SigningKey"] = Convert.ToBase64String(SigningKey),
            }));
    }
}
