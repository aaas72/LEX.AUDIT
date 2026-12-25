using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LexAudit.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLegalReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GoverningLaw",
                table: "Contracts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PartyRelation",
                table: "Contracts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LegalReviewJson",
                table: "AuditReports",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GoverningLaw",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "PartyRelation",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "LegalReviewJson",
                table: "AuditReports");
        }
    }
}
