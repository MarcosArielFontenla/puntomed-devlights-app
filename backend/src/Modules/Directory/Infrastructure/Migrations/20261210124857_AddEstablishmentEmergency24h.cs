using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoMed.Modules.Directory.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEstablishmentEmergency24h : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasEmergency24h",
                schema: "directory",
                table: "establishments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Datos de demostración: las bases ya creadas no vuelven a pasar por el seeder
            migrationBuilder.Sql("""
            UPDATE directory.establishments SET "HasEmergency24h" = TRUE
            WHERE "Name" IN ('Clínica Demo Santa Lucía', 'Sanatorio Demo del Litoral',
                             'Policlínico Demo Norte', 'Hospital Demo Regional');
            """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasEmergency24h",
                schema: "directory",
                table: "establishments");
        }
    }
}
