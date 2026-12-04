using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoMed.Modules.Professionals.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProfessionalIsActive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "professionals",
                table: "professionals",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            // Backfill existing profiles; new profiles get their state from the domain model.
            migrationBuilder.Sql("""
                ALTER TABLE professionals.professionals ALTER COLUMN "IsActive" DROP DEFAULT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "professionals",
                table: "professionals");
        }
    }
}
