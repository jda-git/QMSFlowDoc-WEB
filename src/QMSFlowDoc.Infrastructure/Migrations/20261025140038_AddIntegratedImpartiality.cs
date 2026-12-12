using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddIntegratedImpartiality : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ImpartialityCases",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    CaseNumber = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    TemplateVersion = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    StatementJson = table.Column<string>(type: "TEXT", nullable: false),
                    DeclarantUserId = table.Column<string>(type: "TEXT", nullable: false),
                    DeclarantName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    DeclarantPosition = table.Column<string>(type: "TEXT", nullable: true),
                    DeclarantDepartment = table.Column<string>(type: "TEXT", nullable: true),
                    InvolvedUsersJson = table.Column<string>(type: "TEXT", nullable: false),
                    InvolvedPeopleSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    SignedEvidenceSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    RequiresInstitutionalReview = table.Column<bool>(type: "INTEGER", nullable: false),
                    ChangeReason = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SubmittedByName = table.Column<string>(type: "TEXT", nullable: true),
                    SubmittedByDeclarant = table.Column<bool>(type: "INTEGER", nullable: false),
                    AnnulledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AnnulledByName = table.Column<string>(type: "TEXT", nullable: true),
                    AnnulmentReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImpartialityCases", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ImpartialityCaseReviews",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    CaseId = table.Column<string>(type: "TEXT", nullable: false),
                    Number = table.Column<int>(type: "INTEGER", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    AssessmentJson = table.Column<string>(type: "TEXT", nullable: false),
                    OwnerName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    EvidenceSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    AssessedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    AssessedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    AssessedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    AssessedByRoles = table.Column<string>(type: "TEXT", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ClosedByName = table.Column<string>(type: "TEXT", nullable: true),
                    ActualResidualRisk = table.Column<int>(type: "INTEGER", nullable: true),
                    EffectivenessVerification = table.Column<string>(type: "TEXT", nullable: true),
                    ClosureEvidenceSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    MeasuresContinue = table.Column<bool>(type: "INTEGER", nullable: false),
                    MeasureReviewDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MeasuresEndedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MeasuresEndedByName = table.Column<string>(type: "TEXT", nullable: true),
                    MeasuresEndReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImpartialityCaseReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ImpartialityCaseReviews_ImpartialityCases_CaseId",
                        column: x => x.CaseId,
                        principalTable: "ImpartialityCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ImpartialityCaseReviews_CaseId_Number",
                table: "ImpartialityCaseReviews",
                columns: new[] { "CaseId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImpartialityCases_CaseNumber",
                table: "ImpartialityCases",
                column: "CaseNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImpartialityCases_DeclarantUserId_Status",
                table: "ImpartialityCases",
                columns: new[] { "DeclarantUserId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImpartialityCaseReviews");

            migrationBuilder.DropTable(
                name: "ImpartialityCases");
        }
    }
}
