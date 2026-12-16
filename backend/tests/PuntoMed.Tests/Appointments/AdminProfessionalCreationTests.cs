using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Directory.Infrastructure;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Identity.Infrastructure.Provisioning;
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Infrastructure;
using Xunit;

namespace PuntoMed.Tests.Appointments;

public sealed partial class BookingApiTests
{
    private const string AdminProfiles = "/api/admin/professionals";

    private static async Task<string> CreateAdminTokenAsync(HttpClient client, IServiceProvider services)
    {
        var password = Guid.NewGuid().ToString("N");
        var email = $"admin-{Guid.NewGuid():N}@example.test";
        await services.GetRequiredService<IdentityProvisioner>().ProvisionAsync(new IdentityProvisioningOptions
        {
            Admin = new DemoAccountOptions { Email = email, Password = password }
        });
        return await LoginAsync(client, email, password);
    }

    private static Task<HttpResponseMessage> SubmitJsonAsync(HttpClient client, HttpMethod method,
        string path, object body, string? token)
    {
        var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request);
    }

    [BookingPostgresFact]
    public async Task Admin_creates_one_draft_with_new_professional_identity_and_only_active_references()
    {
        await using var host = await StartAppointmentsHostAsync();
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var admin = await CreateAdminTokenAsync(client, services);
        var patient = await RegisterPatientAsync(client);
        var identity = services.GetRequiredService<IdentityDbContext>();
        var directory = services.GetRequiredService<DirectoryDbContext>();
        var profiles = services.GetRequiredService<ProfessionalsDbContext>();
        var password = Guid.NewGuid().ToString("N");
        var email = $"staff-{Guid.NewGuid():N}@example.test";
        var input = new {
            registrationNumber = "QA-12", jurisdiction = "Corrientes",
            name = "Profesional ficticia", email, password, contact = "Consultorio ficticio",
            establishmentId = await directory.Establishments.Where(c => c.IsActive).Select(c => c.Id).FirstAsync(),
            specialtyId = await directory.Specialties.Where(s => s.IsActive).Select(s => s.Id).FirstAsync(),
            coverageIds = new[] { await directory.Coverages.Where(c => c.IsActive).Select(c => c.Id).FirstAsync() },
            acceptsPrivateCare = false
        };
        Task<HttpResponseMessage> Post(object body, string? token) =>
            SubmitJsonAsync(client, HttpMethod.Post, AdminProfiles, body, token);

        Assert.Equal(HttpStatusCode.BadRequest, (await Post(input with { jurisdiction = " " }, admin)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(input with { registrationNumber = "<>" }, admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(input, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(input, patient.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(input with { password = string.Empty }, admin)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(input with { coverageIds = Array.Empty<Guid>() }, admin)).StatusCode);
        var inactive = await directory.Coverages.Where(c => !c.IsActive).Select(c => c.Id).FirstAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(input with { coverageIds = new[] { inactive } }, admin)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(input with { establishmentId = Guid.NewGuid() }, admin)).StatusCode);
        var inactiveCenter = await directory.Establishments.Where(c => !c.IsActive).Select(c => c.Id).FirstAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(input with { establishmentId = inactiveCenter }, admin)).StatusCode);
        var inactiveSpecialty = await directory.Specialties.Where(s => !s.IsActive).Select(s => s.Id).FirstAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(input with { specialtyId = inactiveSpecialty }, admin)).StatusCode);
        Assert.False(await identity.Users.AnyAsync(u => u.Email == email));

        var patientUser = await identity.Patients.Where(p => p.Id == patient.PatientId).Select(p => p.UserId).SingleAsync();
        var existing = await identity.Users.AsNoTracking().SingleAsync(u => u.Id == patientUser);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(input with { email = existing.Email!.ToUpperInvariant() }, admin)).StatusCode);
        var unchanged = await identity.Users.AsNoTracking().SingleAsync(u => u.Id == patientUser);
        Assert.Equal(existing.PasswordHash, unchanged.PasswordHash);
        Assert.False(await profiles.Professionals.AnyAsync(p => p.UserId == patientUser));
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/api/appointments/me", patient.Token)).StatusCode);

        var race = await Task.WhenAll(Post(input, admin), Post(input with { email = email.ToUpperInvariant() }, admin));
        var created = Assert.Single(race, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(race, response => response.StatusCode == HttpStatusCode.Conflict);
        var content = await created.Content.ReadAsStringAsync();
        Assert.DoesNotContain(password, content);
        Assert.DoesNotContain("userId", content, StringComparison.OrdinalIgnoreCase);
        var summary = await created.Content.ReadFromJsonAsync<AdminProfessionalSummary>();
        Assert.True(summary!.IsActive);
        Assert.False(summary.IsPublished);
        var user = await identity.Users.SingleAsync(u => u.NormalizedEmail == email.ToUpperInvariant());
        var roleIds = identity.UserRoles.Where(r => r.UserId == user.Id).Select(r => r.RoleId);
        Assert.Equal("Professional", await identity.Roles.Where(r => roleIds.Contains(r.Id)).Select(r => r.Name).SingleAsync());
        var profile = await profiles.Professionals.Include(p => p.Coverages).SingleAsync(p => p.UserId == user.Id);
        Assert.Equal(summary.Id, profile.Id);
        Assert.Equal(input.contact, profile.Contact);
        Assert.Equal(input.coverageIds[0], Assert.Single(profile.Coverages).CoverageId);
        var professional = await LoginAsync(client, email, password);
        Assert.Equal(input.registrationNumber, profile.RegistrationNumber);
        var path = $"{AdminProfiles}/{profile.Id}/registration";
        var change = new { registrationNumber = "QA-44", jurisdiction = "Chaco" };
        foreach (var token in new[] { professional, patient.Token })
            Assert.Equal(HttpStatusCode.Forbidden, (await SubmitJsonAsync(client, HttpMethod.Put, path, change, token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SubmitJsonAsync(client, HttpMethod.Put, path, change, admin)).StatusCode);
        await profiles.Entry(profile).ReloadAsync();
        Assert.Equal(change.registrationNumber, profile.RegistrationNumber);
        Assert.Equal(change.jurisdiction, profile.Jurisdiction);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(input, professional)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/api/professionals/me", professional)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/professionals/{profile.Id}")).StatusCode);

        // Force the second module's insert to fail after Identity has persisted user and role.
        var rollbackEmail = $"rollback-{Guid.NewGuid():N}@example.test";
        await profiles.Database.ExecuteSqlRawAsync("""
            ALTER TABLE professionals.professionals ADD CONSTRAINT qa_reject_contact CHECK ("Contact" <> 'QA rollback')
            """);
        try
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await Post(input with { email = rollbackEmail, contact = "QA rollback" }, admin)).StatusCode);
            Assert.False(await identity.Users.AnyAsync(u => u.Email == rollbackEmail));
            Assert.False(await profiles.Professionals.AnyAsync(p => p.Contact == "QA rollback"));
        }
        finally
        {
            await profiles.Database.ExecuteSqlRawAsync("ALTER TABLE professionals.professionals DROP CONSTRAINT qa_reject_contact");
        }
    }
}
