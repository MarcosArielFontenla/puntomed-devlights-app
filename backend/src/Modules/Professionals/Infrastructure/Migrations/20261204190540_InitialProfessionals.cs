using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoMed.Modules.Professionals.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialProfessionals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "professionals");

            migrationBuilder.CreateTable(
                name: "professionals",
                schema: "professionals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SpecialtyId = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Contact = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    AcceptsPrivateCare = table.Column<bool>(type: "boolean", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_professionals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "professional_coverages",
                schema: "professionals",
                columns: table => new
                {
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    CoverageId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_professional_coverages", x => new { x.ProfessionalId, x.CoverageId });
                    table.ForeignKey(
                        name: "FK_professional_coverages_professionals_ProfessionalId",
                        column: x => x.ProfessionalId,
                        principalSchema: "professionals",
                        principalTable: "professionals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "professional_coverages",
                schema: "professionals");

            migrationBuilder.DropTable(
                name: "professionals",
                schema: "professionals");
        }
    }
}
