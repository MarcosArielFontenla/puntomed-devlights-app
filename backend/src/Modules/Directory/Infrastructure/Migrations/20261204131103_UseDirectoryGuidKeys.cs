using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoMed.Modules.Directory.Infrastructure.Migrations;

public partial class UseDirectoryGuidKeys : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_establishments_localities_LocalityId",
            schema: "directory",
            table: "establishments");

        // Keep the locality FK aligned with its PK on databases that ran InitialDirectory.
        migrationBuilder.Sql("""
            ALTER TABLE directory.establishments ALTER COLUMN "LocalityId" TYPE uuid
                USING ('00000001-0000-4000-8000-' || lpad(to_hex("LocalityId"), 12, '0'))::uuid;
            ALTER TABLE directory.localities ALTER COLUMN "Id" DROP IDENTITY;
            ALTER TABLE directory.localities ALTER COLUMN "Id" TYPE uuid
                USING ('00000001-0000-4000-8000-' || lpad(to_hex("Id"), 12, '0'))::uuid;

            ALTER TABLE directory.establishments ALTER COLUMN "Id" DROP IDENTITY;
            ALTER TABLE directory.establishments ALTER COLUMN "Id" TYPE uuid USING gen_random_uuid();
            ALTER TABLE directory.specialties ALTER COLUMN "Id" DROP IDENTITY;
            ALTER TABLE directory.specialties ALTER COLUMN "Id" TYPE uuid USING gen_random_uuid();
            ALTER TABLE directory.coverages ALTER COLUMN "Id" DROP IDENTITY;
            ALTER TABLE directory.coverages ALTER COLUMN "Id" TYPE uuid USING gen_random_uuid();
            """);

        migrationBuilder.AddForeignKey(
            name: "FK_establishments_localities_LocalityId",
            schema: "directory",
            table: "establishments",
            column: "LocalityId",
            principalSchema: "directory",
            principalTable: "localities",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException(
            "Directory UUID keys cannot be reverted to their original integer values. Restore the backup taken before the migration.");
    }
}
