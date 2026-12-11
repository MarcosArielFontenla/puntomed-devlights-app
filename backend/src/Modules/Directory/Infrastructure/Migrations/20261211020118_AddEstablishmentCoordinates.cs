using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoMed.Modules.Directory.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEstablishmentCoordinates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                schema: "directory",
                table: "establishments",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                schema: "directory",
                table: "establishments",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_establishments_coordinates",
                schema: "directory",
                table: "establishments",
                sql: "(\"Latitude\" IS NULL AND \"Longitude\" IS NULL) OR " +
                     "(\"Latitude\" IS NOT NULL AND \"Longitude\" IS NOT NULL AND " +
                     "\"Latitude\" BETWEEN -90 AND 90 AND \"Longitude\" BETWEEN -180 AND 180)");

            // Inicializa las ubicaciones ficticias de un Demo que ya tenía el catálogo cargado.
            migrationBuilder.Sql("""
                UPDATE directory.establishments AS establishment
                SET "Latitude" = demo.latitude, "Longitude" = demo.longitude
                FROM (VALUES
                    ('Clínica Demo Santa Lucía', 'Av. Demo 1234', '+54 379 000-0001', -27.4708, -58.8335),
                    ('Centro Médico Demo Costanera', 'Calle Ficticia 456', '+54 379 000-0002', -27.4647, -58.8275),
                    ('Sanatorio Demo del Litoral', 'Av. Ejemplo 789', '+54 3777 00-0003', -29.1440, -59.2619),
                    ('Policlínico Demo Norte', 'Av. Imaginaria 100', '+54 362 000-0005', -27.4449, -58.9783),
                    ('Centro Demo Misionero', 'Calle Inventada 55', '+54 376 000-0006', -27.3755, -55.9078)
                ) AS demo(name, address, phone, latitude, longitude)
                WHERE establishment."Name" = demo.name
                  AND establishment."Address" = demo.address
                  AND establishment."Phone" = demo.phone;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_establishments_coordinates",
                schema: "directory",
                table: "establishments");

            migrationBuilder.DropColumn(
                name: "Latitude",
                schema: "directory",
                table: "establishments");

            migrationBuilder.DropColumn(
                name: "Longitude",
                schema: "directory",
                table: "establishments");
        }
    }
}
