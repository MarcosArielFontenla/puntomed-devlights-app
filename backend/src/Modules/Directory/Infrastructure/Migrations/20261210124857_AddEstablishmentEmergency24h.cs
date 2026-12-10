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

            // Completa los registros demo ya sembrados que conservan su contacto ficticio.
            migrationBuilder.Sql("""
            UPDATE directory.establishments AS establishment
            SET "HasEmergency24h" = TRUE
            FROM (VALUES
                ('Clínica Demo Santa Lucía', '+54 379 000-0001'),
                ('Sanatorio Demo del Litoral', '+54 3777 00-0003'),
                ('Policlínico Demo Norte', '+54 362 000-0005'),
                ('Hospital Demo Regional', '+54 3772 00-0007')
            ) AS demo(name, phone)
            WHERE establishment."Name" = demo.name AND establishment."Phone" = demo.phone;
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
