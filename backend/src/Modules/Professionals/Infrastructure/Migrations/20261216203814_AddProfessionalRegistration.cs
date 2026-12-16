using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoMed.Modules.Professionals.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProfessionalRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Jurisdiction",
                schema: "professionals",
                table: "professionals",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegistrationNumber",
                schema: "professionals",
                table: "professionals",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Jurisdiction",
                schema: "professionals",
                table: "professionals");

            migrationBuilder.DropColumn(
                name: "RegistrationNumber",
                schema: "professionals",
                table: "professionals");
        }
    }
}
