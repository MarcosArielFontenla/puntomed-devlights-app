using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoMed.Modules.Directory.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CompleteDemoCenterCoordinates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Ubicaciones ficticias del catálogo de Demo. Los IDs varían entre bases.
            migrationBuilder.Sql("""
                UPDATE directory.establishments AS e
                SET "Latitude" = demo.lat, "Longitude" = demo.lon
                FROM directory.localities AS l
                JOIN (VALUES
                    ('Centro de Especialidades del Río', 'Av. de la Frontera 320', 'Santo Tomé', 'Corrientes', -28.5492, -56.0458),
                    ('Centro Médico del Parque', 'Av. del Parque 1250', 'Corrientes', 'Corrientes', -27.4872, -58.8031),
                    ('Centro Médico del Sur', 'Av. Sarmiento 640', 'Goya', 'Corrientes', -29.1612, -59.2591),
                    ('Clínica Integral Posadas', 'Calle Uruguay 780', 'Posadas', 'Misiones', -27.3913, -55.8912),
                    ('Consultorios Demo Plaza', 'Calle Muestra 321', 'Goya', 'Corrientes', -29.1365, -59.2503),
                    ('Consultorios Médicos del Centro', 'Calle Belgrano 850', 'Corrientes', 'Corrientes', -27.4743, -58.8172),
                    ('Instituto Médico Mercedes', 'Calle San Martín 420', 'Mercedes', 'Corrientes', -29.1836, -58.0774)
                ) AS demo(name, address, locality, province, lat, lon)
                  ON l."Name" = demo.locality AND l."Province" = demo.province
                WHERE e."LocalityId" = l."Id"
                  AND e."Name" = demo.name AND e."Address" = demo.address
                  AND e."IsActive" AND l."IsActive"
                  AND e."Latitude" IS NULL AND e."Longitude" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No borrar ubicaciones que podrían haber existido antes de esta migración.
        }
    }
}
