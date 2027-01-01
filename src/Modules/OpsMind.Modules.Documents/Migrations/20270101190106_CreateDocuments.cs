using Microsoft.EntityFrameworkCore.Migrations;

namespace OpsMind.Modules.Documents.Migrations;

internal partial class CreateDocuments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "documents");

        migrationBuilder.CreateTable(
            name: "Documents",
            schema: "documents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                Hash = table.Column<byte[]>(type: "bytea", nullable: false),
                UploadedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                Status = table.Column<string>(type: "text", nullable: false),
                Failure = table.Column<string>(type: "text", nullable: true),
                Language = table.Column<string>(type: "text", nullable: true),
                SectionCount = table.Column<int>(type: "integer", nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                ClaimedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Documents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Files",
            schema: "documents",
            columns: table => new
            {
                DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                Content = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Files", x => x.DocumentId);
                table.ForeignKey(
                    name: "FK_Files_Documents_DocumentId",
                    column: x => x.DocumentId,
                    principalSchema: "documents",
                    principalTable: "Documents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Sections",
            schema: "documents",
            columns: table => new
            {
                DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                Page = table.Column<int>(type: "integer", nullable: true),
                Heading = table.Column<string>(type: "text", nullable: true),
                FromLine = table.Column<int>(type: "integer", nullable: true),
                ToLine = table.Column<int>(type: "integer", nullable: true),
                Text = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sections", x => new { x.DocumentId, x.Number });
                table.ForeignKey(
                    name: "FK_Sections_Documents_DocumentId",
                    column: x => x.DocumentId,
                    principalSchema: "documents",
                    principalTable: "Documents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Documents_Queue",
            schema: "documents",
            table: "Documents",
            column: "UploadedAtUtc",
            filter: "\"Status\" IN ('Pending', 'Processing')");

        migrationBuilder.CreateIndex(
            name: "IX_Documents_TenantId_Hash",
            schema: "documents",
            table: "Documents",
            columns: new[] { "TenantId", "Hash" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Files",
            schema: "documents");

        migrationBuilder.DropTable(
            name: "Sections",
            schema: "documents");

        migrationBuilder.DropTable(
            name: "Documents",
            schema: "documents");
    }
}
