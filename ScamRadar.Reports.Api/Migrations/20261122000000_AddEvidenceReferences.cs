using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScamRadar.Reports.Api.Migrations;

public partial class AddEvidenceReferences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string[]>(
            name: "evidence_references",
            table: "reports",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'::text[]");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "evidence_references", table: "reports");
}
