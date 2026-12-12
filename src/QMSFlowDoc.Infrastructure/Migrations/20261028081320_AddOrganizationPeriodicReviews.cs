using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizationPeriodicReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrganizationPeriodicReviews",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    AssignmentId = table.Column<string>(type: "TEXT", nullable: false),
                    PreviousReviewId = table.Column<string>(type: "TEXT", nullable: true),
                    AssignmentSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    AssignmentHash = table.Column<string>(type: "TEXT", nullable: false),
                    CheckedSourcesSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    FormJson = table.Column<string>(type: "TEXT", nullable: false),
                    ContentHash = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationPeriodicReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationPeriodicReviews_OrganizationAssignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "OrganizationAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationPeriodicReviews_OrganizationPeriodicReviews_PreviousReviewId",
                        column: x => x.PreviousReviewId,
                        principalTable: "OrganizationPeriodicReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationPeriodicReviews_AssignmentId_RecordedAt",
                table: "OrganizationPeriodicReviews",
                columns: new[] { "AssignmentId", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationPeriodicReviews_PreviousReviewId",
                table: "OrganizationPeriodicReviews",
                column: "PreviousReviewId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE TEMP TABLE __QmsOrgReviewDownGuard (Count INTEGER CHECK (Count = 0)); INSERT INTO __QmsOrgReviewDownGuard SELECT COUNT(*) FROM OrganizationPeriodicReviews; DROP TABLE __QmsOrgReviewDownGuard;");
            migrationBuilder.DropTable(
                name: "OrganizationPeriodicReviews");
        }
    }
}
