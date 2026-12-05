using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoMed.Modules.Professionals.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueIndexOnProfessionalUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_professionals_UserId",
                schema: "professionals",
                table: "professionals",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_professionals_UserId",
                schema: "professionals",
                table: "professionals");
        }
    }
}
