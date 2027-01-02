using Microsoft.EntityFrameworkCore.Migrations;

namespace OpsMind.Modules.Documents.Migrations;

internal partial class RecordUploader : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<Guid>(
            name: "UploadedBy",
            schema: "documents",
            table: "Documents",
            type: "uuid",
            nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(
            name: "UploadedBy",
            schema: "documents",
            table: "Documents");
}
