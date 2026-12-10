using Npgsql;

namespace PuntoMed.API.Registration;

internal static class PostgresConnection
{
    public static string? Resolve(IConfiguration configuration)
    {
        var existing = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(existing)) return existing;

        string[] keys = ["PGHOST", "PGPORT", "PGDATABASE", "PGUSER", "PGPASSWORD"];
        var values = keys.Select(key => configuration[key]).ToArray();
        if (values.All(string.IsNullOrWhiteSpace)) return null;
        if (values.Any(string.IsNullOrWhiteSpace) || !int.TryParse(values[1], out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException("Configurá PGHOST, PGPORT, PGDATABASE, PGUSER y PGPASSWORD juntos.");

        return new NpgsqlConnectionStringBuilder
        {
            Host = values[0]!, Port = port, Database = values[2], Username = values[3], Password = values[4]
        }.ConnectionString;
    }
}
