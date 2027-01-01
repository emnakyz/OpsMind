using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace OpsMind.Modules.Documents.Migrations;

internal partial class AddChunks : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LastEmbeddingAtUtc",
            schema: "documents",
            table: "Turns",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Chunks",
            schema: "documents",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                SectionNumber = table.Column<int>(type: "integer", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                Context = table.Column<string>(type: "text", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false),
                Language = table.Column<string>(type: "text", nullable: true),
                EmbeddingModel = table.Column<string>(type: "text", nullable: true),
                EmbeddingFailedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Chunks", x => x.Id);
                table.ForeignKey(
                    name: "FK_Chunks_Sections_DocumentId_SectionNumber",
                    columns: x => new { x.DocumentId, x.SectionNumber },
                    principalSchema: "documents",
                    principalTable: "Sections",
                    principalColumns: new[] { "DocumentId", "Number" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Chunks_DocumentId_SectionNumber_Number",
            schema: "documents",
            table: "Chunks",
            columns: new[] { "DocumentId", "SectionNumber", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Chunks_EmbeddingModel",
            schema: "documents",
            table: "Chunks",
            column: "EmbeddingModel");

        // By hand: Entity Framework has no type for vectors. A schema for everybody, because an extension exists once per database.
        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS vector SCHEMA public;");

        // English rules turn "I" into "i", Turkish ones turn it into "ı", and a Turkish document contains both: "SIZINTI" and "INFO". So it is indexed twice:
        // with Turkish rules, and in a form in which all of them are "i". The other languages need only that form. A search uses the same forms.
        // Without slashes, because PostgreSQL takes "TCP/IP" for the path of a file and would not find "IP".
        // For the same reason the name of the document counts twice, as it is and cut into words: "vpn-guide.md" is also found by "vpn".
        const string text = """("Context" || ' ' || translate("Context", '-_.', '   ') || ' ' || "Text")""";
        migrationBuilder.Sql(
            $"""
            ALTER TABLE documents."Chunks"
                ADD COLUMN "Embedding" public.halfvec(1024),
                ADD COLUMN "Words" tsvector NOT NULL GENERATED ALWAYS AS (
                    CASE "Language"
                        WHEN 'tr' THEN to_tsvector('turkish', translate({text}, 'Iİ/', 'ıi ')) || to_tsvector('simple', translate({text}, 'Iİı/', 'iii '))
                        WHEN 'en' THEN to_tsvector('english', translate({text}, 'Iİı/', 'iii '))
                        ELSE to_tsvector('simple', translate({text}, 'Iİı/', 'iii '))
                    END) STORED;
            CREATE INDEX "IX_Chunks_Words" ON documents."Chunks" USING gin ("Words");
            """);
    }

    // The extension stays, because something else may use it by now.
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Chunks",
            schema: "documents");

        migrationBuilder.DropColumn(
            name: "LastEmbeddingAtUtc",
            schema: "documents",
            table: "Turns");
    }
}
