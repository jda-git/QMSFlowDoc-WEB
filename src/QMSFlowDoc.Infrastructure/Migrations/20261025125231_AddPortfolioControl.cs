using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPortfolioControl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PortfolioRecords",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RecordNumber = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    EvaluationVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    TemplateVersion = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    PayloadJson = table.Column<string>(type: "TEXT", nullable: false),
                    PreviousRecordId = table.Column<string>(type: "TEXT", nullable: true),
                    ChangeReason = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ApprovedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ApprovalNotes = table.Column<string>(type: "TEXT", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ClosedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ClosureVerification = table.Column<string>(type: "TEXT", nullable: true),
                    ReconciliationEvidence = table.Column<string>(type: "TEXT", nullable: true),
                    CommunicationEvidence = table.Column<string>(type: "TEXT", nullable: true),
                    ReleaseVerification = table.Column<string>(type: "TEXT", nullable: true),
                    ClosureDocumentsSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    AnnulledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AnnulledByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    AnnulmentReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PortfolioRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PortfolioRecords_PortfolioRecords_PreviousRecordId",
                        column: x => x.PreviousRecordId,
                        principalTable: "PortfolioRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioRecords_PreviousRecordId",
                table: "PortfolioRecords",
                column: "PreviousRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioRecords_RecordNumber_EvaluationVersion",
                table: "PortfolioRecords",
                columns: new[] { "RecordNumber", "EvaluationVersion" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PortfolioRecords");
        }
    }
}
