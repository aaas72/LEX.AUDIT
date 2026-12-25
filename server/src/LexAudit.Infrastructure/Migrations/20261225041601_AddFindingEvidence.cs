using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LexAudit.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFindingEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Model",
                table: "AuditReports",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PlaybookVersion",
                table: "AuditReports",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "NeedsReview",
                table: "AuditFindings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RuleCode",
                table: "AuditFindings",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Model",
                table: "AuditReports");

            migrationBuilder.DropColumn(
                name: "PlaybookVersion",
                table: "AuditReports");

            migrationBuilder.DropColumn(
                name: "NeedsReview",
                table: "AuditFindings");

            migrationBuilder.DropColumn(
                name: "RuleCode",
                table: "AuditFindings");
        }
    }
}
