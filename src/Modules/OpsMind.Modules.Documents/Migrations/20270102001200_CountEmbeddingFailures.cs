using Microsoft.EntityFrameworkCore.Migrations;

namespace OpsMind.Modules.Documents.Migrations;

internal partial class CountEmbeddingFailures : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EmbeddingFailedAtUtc",
            schema: "documents",
            table: "Chunks");

        migrationBuilder.AddColumn<int>(
            name: "EmbeddingFailures",
            schema: "documents",
            table: "Chunks",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EmbeddingFailures",
            schema: "documents",
            table: "Chunks");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "EmbeddingFailedAtUtc",
            schema: "documents",
            table: "Chunks",
            type: "timestamp with time zone",
            nullable: true);
    }
}
