using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoMed.Modules.Appointments.Infrastructure;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Directory.Infrastructure;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Identity.Infrastructure.Provisioning;
using PuntoMed.Modules.Professionals.Domain;
using PuntoMed.Modules.Professionals.Infrastructure;
using PuntoMed.Modules.Scheduling.Infrastructure;

namespace PuntoMed.Tests.Appointments;

public sealed partial class BookingApiTests
{
    private async Task<WebApplicationFactory<Program>> StartAppointmentsHostAsync()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable));
        if (connection.Host != "127.0.0.1" || connection.Port == 55432 || connection.Database != "puntomed_booking_api_test")
            throw new InvalidOperationException("Expected a disposable booking database.");

        var host = factory.WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:DefaultConnection", connection.ConnectionString));
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        DbContext[] contexts = [services.GetRequiredService<IdentityDbContext>(), services.GetRequiredService<DirectoryDbContext>(),
            services.GetRequiredService<ProfessionalsDbContext>(), services.GetRequiredService<SchedulingDbContext>(),
            services.GetRequiredService<AppointmentsDbContext>()];
        foreach (var db in contexts) await db.Database.MigrateAsync();
        await host.Services.SeedDirectoryDemoDataAsync();
        await services.GetRequiredService<IdentityProvisioner>().ProvisionAsync(null);
        return host;
    }

    private static async Task<Professional> CreateProfileAsync(IServiceProvider services, Guid userId)
    {
        var directory = services.GetRequiredService<DirectoryDbContext>();
        var db = services.GetRequiredService<ProfessionalsDbContext>();
        var profile = new Professional
        {
            Id = Guid.NewGuid(), UserId = userId, Name = "Profesional de prueba", IsPublished = true,
            Contact = "Contacto ficticio", AcceptsPrivateCare = true,
            SpecialtyId = await directory.Specialties.Where(s => s.IsActive).Select(s => s.Id).FirstAsync(),
            EstablishmentId = await directory.Establishments.Where(e => e.IsActive).Select(e => e.Id).FirstAsync(),
        };
        db.Add(profile);
        await db.SaveChangesAsync();
        return profile;
    }

    private async Task<(Guid Id, string Token)> CreateProfessionalAccountAsync(HttpClient client, IServiceProvider services)
    {
        var email = $"professional-{Guid.NewGuid():N}@example.test";
        var password = Guid.NewGuid().ToString("N");
        await services.GetRequiredService<IdentityProvisioner>().ProvisionAsync(new IdentityProvisioningOptions
        {
            Professional = new DemoAccountOptions { Email = email, Password = password }
        });
        var userId = await services.GetRequiredService<IdentityDbContext>().Users
            .Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        var profile = await CreateProfileAsync(services, userId);
        return (profile.Id, await LoginAsync(client, email, password));
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url, string? token)
    {
        using var request = new HttpRequestMessage(method, url);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }
}
