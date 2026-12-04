using System.Net;
using System.Text.Json;
using Xunit;

namespace PuntoMed.Tests;

public sealed class HealthTests(FictionalJwtApiFactory factory)
    : IClassFixture<FictionalJwtApiFactory>
{
    [Fact]
    public async Task Health_returns_public_liveness_as_json()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        var property = Assert.Single(json.RootElement.EnumerateObject());
        Assert.Equal("status", property.Name);
        Assert.Equal("ok", property.Value.GetString());
    }
}
