using System.Globalization;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using PuntoMed.Modules.Directory.Infrastructure;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using Xunit;

namespace PuntoMed.Tests;

public sealed class IdentityAuthenticationTests
{
    internal const string DatabaseVariable = "PUNTOMED_IDENTITY_LOGIN_TEST_CONNECTION";
    private const string LoginPath = "/api/auth/login";
    private const string MePath = "/api/auth/me";

    [Theory]
    [InlineData("signature")]
    [InlineData("algorithm")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("expired")]
    [InlineData("future")]
    [InlineData("long")]
    [InlineData("inverted")]
    [InlineData("date-string")]
    [InlineData("date-fraction")]
    [InlineData("role-array")]
    [InlineData("role-multiple")]
    [InlineData("role-duplicate")]
    [InlineData("role-unknown")]
    [InlineData("role-number")]
    [InlineData("subject-format")]
    [InlineData("subject-empty")]
    [InlineData("subject-number")]
    [InlineData("duplicate-sub")]
    [InlineData("duplicate-iss")]
    [InlineData("duplicate-aud")]
    [InlineData("duplicate-iat")]
    [InlineData("duplicate-exp")]
    [InlineData("duplicate-jti")]
    [InlineData("missing-sub")]
    [InlineData("missing-role")]
    [InlineData("missing-iss")]
    [InlineData("missing-aud")]
    [InlineData("missing-iat")]
    [InlineData("missing-exp")]
    [InlineData("missing-jti")]
    public async Task Malformed_bearer_token_is_rejected_before_database_access(string defect)
    {
        await using var root = new FictionalJwtApiFactory();
        await using var factory = root.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Port=1;Database=unavailable",
                })));
        using var client = factory.CreateClient();
        var token = SignToken(root.SigningKey, defect);
        using var response = await GetAsync(client, MePath, token);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.False((await response.Content.ReadAsStringAsync()).Contains(token, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Public_routes_and_login_limit_do_not_depend_on_bearer_or_registration_budget()
    {
        await using var root = new FictionalJwtApiFactory();
        using var client = root.CreateClient();
        var token = SignToken(root.SigningKey, "");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        for (var i = 0; i < 10; i++)
        {
            using var response = await LoginAsync(client, "", "fictitious");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("Revisá los datos enviados.", problem.RootElement.GetProperty("title").GetString());
            Assert.True(response.Headers.CacheControl?.NoStore);
        }

        var attempts = await Task.WhenAll(Enumerable.Range(1, 3).Select(async i =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, LoginPath)
            {
                Content = JsonContent.Create(new { email = "", password = "" }),
            };
            request.Headers.Add("X-Forwarded-For", $"192.0.2.{i}");
            return await client.SendAsync(request);
        }));
        foreach (var attempt in attempts)
        {
            using (attempt)
            {
                Assert.Equal(HttpStatusCode.TooManyRequests, attempt.StatusCode);
                Assert.NotNull(attempt.Headers.RetryAfter);
                Assert.True(attempt.Headers.CacheControl?.NoStore);
            }
        }
        using var registration = await client.PostAsJsonAsync("/api/auth/register",
            new { displayName = "", email = "", password = "" });
        Assert.Equal(HttpStatusCode.BadRequest, registration.StatusCode);
        using var healthAfter = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, healthAfter.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Login_rejects_oversized_bodies_before_database_access(bool chunked)
    {
        await using var root = new FictionalJwtApiFactory();
        using var client = root.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, LoginPath);
        var payload = new { email = "patient@example.test", password = new string('x', 8192) };
        request.Content = chunked ? JsonContent.Create(payload) : new StringContent(JsonSerializer.Serialize(payload));
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        if (chunked)
        {
            request.Headers.TransferEncodingChunked = true;
        }
        else
        {
            request.Content.Headers.ContentLength = (await request.Content.ReadAsByteArrayAsync()).Length;
        }

        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [LoginPostgresFact]
    public async Task Login_authenticates_roles_tracks_failures_and_checks_current_account_state()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(DatabaseVariable));
        Assert.Equal("127.0.0.1", connection.Host);
        Assert.NotEqual(55432, connection.Port);
        Assert.Equal("puntomed_identity_login_test", connection.Database);
        await using var root = new FictionalJwtApiFactory();
        using var logs = new LoginLogCollector();
        await using var factory = root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = connection.ConnectionString }));
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services =>
            {
                services.AddDbContext<IdentityDbContext>(options => options.UseNpgsql(connection.ConnectionString));
                services.AddControllers().AddApplicationPart(typeof(AuthorizationProbeController).Assembly);
            });
        });
        using var client = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        Assert.True(connection.ConnectionString == db.Database.GetConnectionString(),
            "Identity did not use the isolated test database.");
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { IdentityRoles.Patient, IdentityRoles.Admin, IdentityRoles.Professional, "Unrecognized" })
        {
            Assert.True((await roles.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.NewGuid() })).Succeeded);
        }

        var password = $" {Guid.NewGuid():N} ";
        var patient = await CreateAsync("patient@example.test", true, IdentityRoles.Patient);
        var profile = new Patient(patient.Id, "Ana María");
        db.Patients.Add(profile);
        await db.SaveChangesAsync();
        var professional = await CreateAsync("professional@example.test", true, IdentityRoles.Professional);
        var admin = await CreateAsync("admin@example.test", true, IdentityRoles.Admin);
        var inactive = await CreateAsync("inactive@example.test", false, IdentityRoles.Patient);
        var unknown = await CreateAsync("unknown@example.test", true, "Unrecognized");
        var multiple = await CreateAsync("multiple@example.test", true, IdentityRoles.Patient, IdentityRoles.Admin);
        var noRole = await CreateAsync("norole@example.test", true);

        async Task<ApplicationUser> CreateAsync(string email, bool active, params string[] accountRoles)
        {
            var user = new ApplicationUser { Email = email, UserName = email, IsActive = active };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            foreach (var role in accountRoles)
            {
                Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            }
            return user;
        }

        var tokens = new Dictionary<string, string>();
        foreach (var (user, role, patientId) in new[]
        {
            (patient, IdentityRoles.Patient, (Guid?)profile.Id),
            (professional, IdentityRoles.Professional, null),
            (admin, IdentityRoles.Admin, null),
        })
        {
            using var response = await LoginAsync(client, $"  {user.Email!.ToUpperInvariant()}  ", password);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            using var session = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(3, session.RootElement.EnumerateObject().Count());
            Assert.Equal("Bearer", session.RootElement.GetProperty("tokenType").GetString());
            Assert.InRange(session.RootElement.GetProperty("expiresAtUtc").GetDateTimeOffset(),
                DateTimeOffset.UtcNow.AddMinutes(14).AddSeconds(50), DateTimeOffset.UtcNow.AddMinutes(15));
            var token = session.RootElement.GetProperty("accessToken").GetString()!;
            tokens[role] = token;
            using var me = await GetAsync(client, MePath, token);
            Assert.Equal(HttpStatusCode.OK, me.StatusCode);
            Assert.True(me.Headers.CacheControl?.NoStore);
            using var details = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
            Assert.Equal(3, details.RootElement.EnumerateObject().Count());
            Assert.Equal(user.Id, details.RootElement.GetProperty("userId").GetGuid());
            Assert.Equal(role, details.RootElement.GetProperty("role").GetString());
            var returnedPatient = details.RootElement.GetProperty("patientId");
            Assert.Equal(patientId, returnedPatient.ValueKind == JsonValueKind.Null ? null : returnedPatient.GetGuid());
            using var destination = await GetAsync(client, $"/test-auth/{role}", token);
            Assert.Equal(HttpStatusCode.OK, destination.StatusCode);
        }

        using var absent = await GetAsync(client, MePath, null);
        Assert.Equal(HttpStatusCode.Unauthorized, absent.StatusCode);
        using var forbidden = await GetAsync(client, "/test-auth/Admin", tokens[IdentityRoles.Patient]);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        var alternateRole = SignToken(root.SigningKey, "alternate-role", patient.Id);
        using var alternateForbidden = await GetAsync(client, "/test-auth/Admin", alternateRole);
        Assert.Equal(HttpStatusCode.Forbidden, alternateForbidden.StatusCode);

        var rejected = new List<string>();
        foreach (var email in new[] { inactive.Email, unknown.Email, multiple.Email, noRole.Email, "absent@example.test" })
        {
            using var response = await LoginAsync(client, email!, password);
            rejected.Add(await FailureTitleAsync(response));
        }
        using (var invalid = await LoginAsync(client, patient.Email!, password.Trim()))
        {
            rejected.Add(await FailureTitleAsync(invalid));
        }
        Assert.Single(rejected.Distinct());
        db.ChangeTracker.Clear();
        Assert.Equal(1, (await db.Users.SingleAsync(user => user.Id == patient.Id)).AccessFailedCount);
        using (var recovered = await LoginAsync(client, patient.Email!, password))
        {
            Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
        }
        db.ChangeTracker.Clear();
        Assert.Equal(0, (await db.Users.SingleAsync(user => user.Id == patient.Id)).AccessFailedCount);

        await using var counterHost = factory.WithWebHostBuilder(_ => { });
        using var counterClient = counterHost.CreateClient();
        var badAttempts = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => LoginAsync(counterClient, patient.Email!, "no coincide")));
        foreach (var response in badAttempts)
        {
            using (response)
            {
                Assert.Equal(rejected[0], await FailureTitleAsync(response));
            }
        }
        db.ChangeTracker.Clear();
        var locked = await db.Users.SingleAsync(user => user.Id == patient.Id);
        Assert.InRange(locked.LockoutEnd!.Value, DateTimeOffset.UtcNow.AddMinutes(4), DateTimeOffset.UtcNow.AddMinutes(5));
        using (var lockedLogin = await LoginAsync(counterClient, patient.Email!, password))
        {
            Assert.Equal(rejected[0], await FailureTitleAsync(lockedLogin));
        }
        using (var stillValid = await GetAsync(client, MePath, tokens[IdentityRoles.Patient]))
        {
            Assert.Equal(HttpStatusCode.OK, stillValid.StatusCode);
        }
        locked.LockoutEnd = DateTimeOffset.UtcNow.AddSeconds(-1);
        await db.SaveChangesAsync();
        using (var expiredLockout = await LoginAsync(counterClient, patient.Email!, password))
        {
            Assert.Equal(HttpStatusCode.OK, expiredLockout.StatusCode);
        }
        db.ChangeTracker.Clear();
        await db.Users.Where(user => user.Id == patient.Id).ExecuteUpdateAsync(set => set.SetProperty(user => user.IsActive, false));
        using (var deactivated = await GetAsync(client, MePath, tokens[IdentityRoles.Patient]))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, deactivated.StatusCode);
        }
        var loadedProfessional = await db.Users.SingleAsync(user => user.Id == professional.Id);
        Assert.True((await users.RemoveFromRoleAsync(loadedProfessional, IdentityRoles.Professional)).Succeeded);
        Assert.True((await users.AddToRoleAsync(loadedProfessional, IdentityRoles.Patient)).Succeeded);
        using (var changed = await GetAsync(client, MePath, tokens[IdentityRoles.Professional]))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, changed.StatusCode);
        }
        await db.Users.Where(user => user.Id == admin.Id).ExecuteDeleteAsync();
        using var deleted = await GetAsync(client, MePath, tokens[IdentityRoles.Admin]);
        Assert.Equal(HttpStatusCode.Unauthorized, deleted.StatusCode);

        var directory = scope.ServiceProvider.GetRequiredService<DirectoryDbContext>();
        Assert.True(connection.ConnectionString == directory.Database.GetConnectionString(),
            "Directory did not use the isolated test database.");
        await directory.Database.ExecuteSqlRawAsync(directory.Database.GenerateCreateScript());
        await using var withoutIdentity = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<IdentityDbContext>(options => options.UseNpgsql(
                "Host=127.0.0.1;Port=1;Database=unavailable;Username=fixture;Timeout=1"))));
        using var publicClient = withoutIdentity.CreateClient();
        using var directoryResponse = await GetAsync(publicClient, "/api/directory/establishments", tokens[IdentityRoles.Patient]);
        Assert.Equal(HttpStatusCode.OK, directoryResponse.StatusCode);
        Assert.Empty((await directoryResponse.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
        var forbiddenValues = tokens.Values.Append(password).Append(locked.PasswordHash!).Append(Convert.ToBase64String(root.SigningKey));
        Assert.True(!logs.Messages.Any(message => forbiddenValues.Any(value => message.Contains(value, StringComparison.Ordinal))),
            "Authentication logs contained sensitive values.");
    }

    [Fact]
    public async Task Operational_database_failure_is_not_reported_as_bad_credentials()
    {
        await using var root = new FictionalJwtApiFactory();
        await using var host = root.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<IdentityDbContext>(options => options.UseNpgsql(
                "Host=127.0.0.1;Port=1;Database=unavailable;Username=fixture;Timeout=1"))));
        using var client = host.CreateClient();
        var token = SignToken(root.SigningKey, "");
        using var protectedResponse = await GetAsync(client, MePath, token);
        Assert.Equal(HttpStatusCode.InternalServerError, protectedResponse.StatusCode);
        Assert.Contains("No pudimos completar la solicitud.", await protectedResponse.Content.ReadAsStringAsync());
        using var login = await LoginAsync(client, "someone@example.test", "a fictional password");
        Assert.Equal(HttpStatusCode.InternalServerError, login.StatusCode);
        using var health = await GetAsync(client, "/health", token);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    private static async Task<string> FailureTitleAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("title").GetString()!;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync(LoginPath, new { email, password });

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return await client.SendAsync(request);
    }

    private static string SignToken(byte[] key, string defect, Guid? userId = null)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var claims = new Dictionary<string, string>
        {
            ["sub"] = JsonSerializer.Serialize((userId ?? Guid.NewGuid()).ToString("D")),
            ["role"] = "\"Patient\"",
            ["iss"] = JsonSerializer.Serialize(FictionalJwtApiFactory.Issuer),
            ["aud"] = JsonSerializer.Serialize(FictionalJwtApiFactory.Audience),
            ["iat"] = Number(now),
            ["exp"] = Number(now + 900),
            ["jti"] = "\"test-token-id\"",
        };
        var duplicate = defect.StartsWith("duplicate-", StringComparison.Ordinal) ? defect[10..] : null;
        switch (defect)
        {
            case "alternate-role": claims["Role"] = "\"Admin\""; break;
            case "role-array": claims["role"] = """["Patient"]"""; break;
            case "role-multiple": claims["role"] = """["Patient","Admin"]"""; break;
            case "role-duplicate": duplicate = "role"; break;
            case "role-unknown": claims["role"] = "\"Unknown\""; break;
            case "role-number": claims["role"] = "42"; break;
            case "subject-format": claims["sub"] = JsonSerializer.Serialize(Guid.NewGuid().ToString("N")); break;
            case "subject-empty": claims["sub"] = JsonSerializer.Serialize(Guid.Empty); break;
            case "subject-number": claims["sub"] = "42"; break;
            case "issuer": claims["iss"] = "\"OtherIssuer\""; break;
            case "audience": claims["aud"] = "\"OtherAudience\""; break;
            case "expired": claims["iat"] = Number(now - 1000); claims["exp"] = Number(now - 100); break;
            case "future": claims["iat"] = Number(now + 90); claims["exp"] = Number(now + 300); break;
            case "long": claims["exp"] = Number(now + 901); break;
            case "inverted": claims["iat"] = Number(now + 20); claims["exp"] = Number(now + 10); break;
            case "date-string": claims["iat"] = JsonSerializer.Serialize(Number(now)); break;
            case "date-fraction": claims["exp"] += ".5"; break;
        }
        if (defect.StartsWith("missing-", StringComparison.Ordinal))
        {
            claims.Remove(defect[8..]);
        }
        var members = claims.Select(claim => $"\"{claim.Key}\":{claim.Value}");
        if (duplicate is not null)
        {
            members = members.Append($"\"{duplicate}\":{claims[duplicate]}");
        }
        var algorithm = defect == "algorithm" ? "HS384" : "HS256";
        var input = Encode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { alg = algorithm, typ = "JWT" }))) +
            "." + Encode(Encoding.UTF8.GetBytes("{" + string.Join(",", members) + "}"));
        var inputBytes = Encoding.UTF8.GetBytes(input);
        var signature = algorithm == "HS384"
            ? HMACSHA384.HashData(key, inputBytes)
            : HMACSHA256.HashData(defect == "signature" ? RandomNumberGenerator.GetBytes(32) : key, inputBytes);
        return input + "." + Encode(signature);
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Encode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed class LoginLogCollector : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => new Collector(Messages);
        public void Dispose() { }

        private sealed class Collector(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                messages.Enqueue(formatter(state, exception) + exception?.ToString());
        }
    }
}

[ApiController]
[Route("test-auth")]
public sealed class AuthorizationProbeController : ControllerBase
{
    [HttpGet("Patient"), Authorize(Policy = "PatientOnly")]
    public IActionResult Patient() => Ok();

    [HttpGet("Professional"), Authorize(Policy = "ProfessionalOnly")]
    public IActionResult Professional() => Ok();

    [HttpGet("Admin"), Authorize(Policy = "AdminOnly")]
    public IActionResult Admin() => Ok();
}

internal sealed class LoginPostgresFactAttribute : FactAttribute
{
    public LoginPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(IdentityAuthenticationTests.DatabaseVariable)))
        {
            Skip = "Requires an isolated local PostgreSQL database for login.";
        }
    }
}
