using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoMed.Modules.Scheduling.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "scheduling");

            migrationBuilder.CreateTable(
                name: "schedule_owners",
                schema: "scheduling",
                columns: table => new
                {
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedule_owners", x => x.ProfessionalId);
                    table.CheckConstraint("CK_schedule_owners_professional_id", "\"ProfessionalId\" <> '00000000-0000-0000-0000-000000000000'::uuid");
                });

            migrationBuilder.CreateTable(
                name: "working_schedules",
                schema: "scheduling",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    DayOfWeek = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_working_schedules", x => x.Id);
                    table.CheckConstraint("CK_working_schedules_minute_precision", " EXTRACT(SECOND FROM \"StartTime\") = 0 AND EXTRACT(SECOND FROM \"EndTime\") = 0 ");
                    table.CheckConstraint("CK_working_schedules_time_range", " \"StartTime\" < \"EndTime\" AND \"EndTime\" < TIME '24:00' ");
                    table.CheckConstraint("CK_working_schedules_weekday", " \"DayOfWeek\" BETWEEN 1 AND 7 ");
                    table.ForeignKey(
                        name: "FK_working_schedules_schedule_owners_ProfessionalId",
                        column: x => x.ProfessionalId,
                        principalSchema: "scheduling",
                        principalTable: "schedule_owners",
                        principalColumn: "ProfessionalId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_working_schedules_ProfessionalId_DayOfWeek_StartTime",
                schema: "scheduling",
                table: "working_schedules",
                columns: new[] { "ProfessionalId", "DayOfWeek", "StartTime" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "working_schedules",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "schedule_owners",
                schema: "scheduling");
        }
    }
}
