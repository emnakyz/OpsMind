using Microsoft.EntityFrameworkCore.Migrations;

namespace OpsMind.Modules.Documents.Migrations;

internal partial class AddWorkerTurns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ClaimedBy",
            schema: "documents",
            table: "Documents",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Turns",
            schema: "documents",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                LastTurnAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Turns", x => x.TenantId);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Turns",
            schema: "documents");

        migrationBuilder.DropColumn(
            name: "ClaimedBy",
            schema: "documents",
            table: "Documents");
    }
}
