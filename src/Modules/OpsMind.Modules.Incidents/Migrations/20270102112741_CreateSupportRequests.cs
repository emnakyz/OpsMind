using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpsMind.Modules.Incidents.Migrations;

/// <inheritdoc />
internal sealed partial class CreateSupportRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "incidents");

        migrationBuilder.CreateTable(
            name: "SupportRequests",
            schema: "incidents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorId = table.Column<Guid>(type: "uuid", nullable: true),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                ProposedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ProposedCategory = table.Column<string>(type: "text", nullable: true),
                CategoryQuote = table.Column<string>(type: "text", nullable: true),
                ProposedAffected = table.Column<string>(type: "text", nullable: true),
                AffectedQuote = table.Column<string>(type: "text", nullable: true),
                ProposedWork = table.Column<string>(type: "text", nullable: true),
                WorkQuote = table.Column<string>(type: "text", nullable: true),
                DecidedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DecidedBy = table.Column<Guid>(type: "uuid", nullable: true),
                Category = table.Column<string>(type: "text", nullable: true),
                Affected = table.Column<string>(type: "text", nullable: true),
                Work = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupportRequests", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SupportRequests_TenantId_CreatedAtUtc",
            schema: "incidents",
            table: "SupportRequests",
            columns: new[] { "TenantId", "CreatedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SupportRequests",
            schema: "incidents");
    }
}
