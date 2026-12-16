using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoMed.Modules.Appointments.Infrastructure;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Directory.Infrastructure;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Identity.Infrastructure.Provisioning;
using PuntoMed.Modules.Professionals.Infrastructure;
using PuntoMed.Modules.Scheduling.Application;
using PuntoMed.Modules.Scheduling.Domain;
using PuntoMed.Modules.Scheduling.Infrastructure;

namespace PuntoMed.API.Commands;

internal static class DemoOperations
{
    public const string Migrate = "migrate-demo";
    public const string Provision = "provision-demo";

    public static async Task<int> RunAsync(WebApplication app, string[] args, string? connectionString)
    {
        var phase = "validación del destino";
        try
        {
            if (args.Length != 1 || !app.Environment.IsProduction() || !IsAuthorizedDemo(app.Configuration, connectionString))
                throw new OperationRejected("El destino no coincide con el servicio Render Demo y el PostgreSQL interno configurados.");

            var provision = args[0] == Provision;
            var options = provision ? ReadAccounts(app.Configuration) : null;
            using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(4));
            var ct = deadline.Token;
            var cfg = new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false };
            await using var gate = new NpgsqlConnection(cfg.ConnectionString);
            await gate.OpenAsync(ct);
            await using (var check = new NpgsqlCommand("SELECT current_database(), current_user", gate))
            await using (var reader = await check.ExecuteReaderAsync(ct))
            {
                if (!await reader.ReadAsync(ct) || reader.GetString(0) != cfg.Database || reader.GetString(1) != cfg.Username)
                    throw new OperationRejected("PostgreSQL respondió con una base o un usuario distinto del destino esperado.");
            }
            // Session lock covers the whole operation, including migrations in separate context connections.
            await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(713620210417)", gate);
            if (await command.ExecuteScalarAsync(ct) is not true)
                throw new OperationRejected("Hay otra operación Demo en curso. Reintentá cuando termine.");

            await using var scope = app.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;
            DbContext[] contexts =
            [
                services.GetRequiredService<IdentityDbContext>(),
                services.GetRequiredService<DirectoryDbContext>(),
                services.GetRequiredService<ProfessionalsDbContext>(),
                services.GetRequiredService<SchedulingDbContext>(),
                services.GetRequiredService<AppointmentsDbContext>()
            ];

            foreach (var db in contexts)
            {
                var name = db.GetType().Name;
                phase = $"revisión de {name}";
                var known = db.Database.GetMigrations().ToArray();
                var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
                if (known.Length == 0 || !applied.SequenceEqual(known.Take(applied.Length)))
                    throw new OperationRejected($"{name}: el historial no coincide con la revisión del artefacto.");
                var pending = known.Skip(applied.Length).ToArray();
                Console.WriteLine($"{name}: aplicadas {applied.Length}; pendientes {pending.Length}.");
                if (pending.Length > 0) Console.WriteLine(string.Join(", ", pending));
                if (provision && pending.Length > 0)
                    throw new OperationRejected("Ejecutá migrate-demo antes del aprovisionamiento.");
            }

            if (!provision)
            {
                foreach (var db in contexts)
                {
                    phase = $"migración de {db.GetType().Name}";
                    await db.Database.MigrateAsync(ct);
                    if ((await db.Database.GetPendingMigrationsAsync(ct)).Any())
                        throw new OperationRejected("Quedaron migraciones pendientes.");
                    Console.WriteLine($"{db.GetType().Name}: actualizado, 0 pendientes.");
                }
            }
            else
            {
                phase = "roles y cuentas";
                var identity = await services.GetRequiredService<IdentityProvisioner>().ProvisionAsync(options);
                var userId = identity.ProfessionalUserId ?? throw new OperationRejected("Falta la cuenta Professional.");
                Console.WriteLine($"Identity: {identity.RolesCreated.Count} roles nuevos; {identity.DemoAccountsCreated.Count} cuentas nuevas; {identity.DemoAccountsPreserved.Count} conservadas.");

                phase = "catálogos";
                await app.Services.SeedDirectoryDemoDataAsync(ct);
                Console.WriteLine("Directory: catálogos verificados.");

                phase = "perfiles y vínculo";
                var profileId = await services.GetRequiredService<ProfessionalsDemoDataSeeder>().SeedLinkedDemoAsync(userId, ct);
                Console.WriteLine("Professionals: perfil demo vinculado.");

                phase = "horario";
                var showcase = await services.GetRequiredService<ProfessionalsDemoDataSeeder>().SeedShowcaseAsync(ct);
                var initializer = services.GetRequiredService<IWeeklyScheduleInitializer>();
                foreach (var id in showcase)
                    await initializer.InitializeAsync(id, DemoWeek.ShowcaseHours(), ct);

                var schedule = Enumerable.Range(1, 5).Select(day => new WorkingInterval(day, new TimeOnly(10, 0), new TimeOnly(13, 0)));
                var created = await initializer.InitializeAsync(profileId, schedule, ct);
                Console.WriteLine(created ? "Scheduling: horario inicial creado." : "Scheduling: horario existente conservado.");
            }

            return 0;
        }
        catch (OperationRejected error)
        {
            Console.Error.WriteLine($"{phase}: {error.Message}");
            return 1;
        }
        catch (IdentityProvisioningException)
        {
            Console.Error.WriteLine($"{phase}: revisá que las cuentas estén activas y tengan el rol configurado, y que el paciente tenga su perfil.");
            return 1;
        }
        catch (Exception error)
        {
            // Provider messages can include connection details or values. Only emit the phase and type.
            Console.Error.WriteLine($"{phase}: la operación falló ({error.GetType().Name}).");
            return 1;
        }
    }

    private static bool IsAuthorizedDemo(IConfiguration settings, string? connectionString)
    {
        var target = settings.GetSection("DemoOperations");
        var db = new NpgsqlConnectionStringBuilder(connectionString);
        var expectedServiceId = target["ServiceId"];
        return target["Environment"] == "Demo" &&
            settings["RENDER"] == "true" && settings["RENDER_SERVICE_TYPE"] == "web" &&
            settings["RENDER_SERVICE_NAME"] == "puntomed-api" &&
            settings["RENDER_GIT_BRANCH"] == "master" && settings["IS_PULL_REQUEST"] != "true" &&
            expectedServiceId is { Length: > 4 } && expectedServiceId.StartsWith("srv-", StringComparison.Ordinal) &&
            expectedServiceId == settings["RENDER_SERVICE_ID"] &&
            db.Host is { Length: > 4 } host && Uri.CheckHostName(host) == UriHostNameType.Dns &&
            host.StartsWith("dpg-", StringComparison.OrdinalIgnoreCase) && !host.Contains('.') &&
            string.Equals(host, target["DatabaseHost"], StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(db.Database) && db.Database == target["DatabaseName"] &&
            !string.IsNullOrWhiteSpace(db.Username) && !string.IsNullOrWhiteSpace(db.Password);
    }

    private static IdentityProvisioningOptions ReadAccounts(IConfiguration configuration)
    {
        if (!configuration.GetValue<bool>("DemoOperations:ProvisionEnabled"))
            throw new OperationRejected("El aprovisionamiento requiere DemoOperations__ProvisionEnabled=true.");
        var accounts = configuration.GetSection("DemoProvisioning").Get<IdentityProvisioningOptions>();
        if (accounts is not { Patient: { } patient, Professional: { } professional, Admin: { } admin })
            throw new OperationRejected("Configurá las tres cuentas en DemoProvisioning.");

        DemoAccountOptions[] values = [patient, professional, admin];
        if (values.Any(a => a.Password is not { Length: >= 15 and <= 128 } || string.IsNullOrWhiteSpace(a.Password)) ||
            values.Select(a => a.Password).Distinct(StringComparer.Ordinal).Count() != values.Length)
            throw new OperationRejected("Las tres contraseñas deben ser distintas y tener entre 15 y 128 caracteres.");

        return accounts;
    }

    private sealed class OperationRejected(string message) : Exception(message);
}
