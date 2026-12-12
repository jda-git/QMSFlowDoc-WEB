using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUrgentDocumentPublications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "UrgentValidUntil",
                table: "DocumentVersions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegularizationJson",
                table: "DocumentPublications",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RegularizedAt",
                table: "DocumentPublications",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegularizedByName",
                table: "DocumentPublications",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegularizedByUserId",
                table: "DocumentPublications",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UrgencyPlanJson",
                table: "DocumentPublications",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "__QmsUrgencyDownGuard" (UrgentCount INTEGER CONSTRAINT Urgent_history_cannot_be_discarded CHECK (UrgentCount = 0));
                INSERT INTO "__QmsUrgencyDownGuard" SELECT COUNT(*) FROM "DocumentPublications" WHERE "UrgencyPlanJson" IS NOT NULL OR "RegularizedAt" IS NOT NULL OR "RegularizationJson" IS NOT NULL;
                INSERT INTO "__QmsUrgencyDownGuard" SELECT COUNT(*) FROM "DocumentVersions" WHERE "UrgentValidUntil" IS NOT NULL;
                DROP TABLE "__QmsUrgencyDownGuard";
                """);
            migrationBuilder.DropColumn(
                name: "UrgentValidUntil",
                table: "DocumentVersions");

            migrationBuilder.DropColumn(
                name: "RegularizationJson",
                table: "DocumentPublications");

            migrationBuilder.DropColumn(
                name: "RegularizedAt",
                table: "DocumentPublications");

            migrationBuilder.DropColumn(
                name: "RegularizedByName",
                table: "DocumentPublications");

            migrationBuilder.DropColumn(
                name: "RegularizedByUserId",
                table: "DocumentPublications");

            migrationBuilder.DropColumn(
                name: "UrgencyPlanJson",
                table: "DocumentPublications");
        }
    }
}
