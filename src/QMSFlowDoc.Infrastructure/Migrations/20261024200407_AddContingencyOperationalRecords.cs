using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddContingencyOperationalRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContingencyIncidents",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RegisterCode = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    IncidentNumber = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    ActivatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Level = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Cause = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    AffectedSystems = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    AffectedScope = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    ResponsiblePerson = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Communications = table.Column<string>(type: "TEXT", nullable: true),
                    NextReviewAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    TemplateVersion = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ClosedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    ClosedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ClosureSummary = table.Column<string>(type: "TEXT", nullable: true),
                    ReconciliationSummary = table.Column<string>(type: "TEXT", nullable: true),
                    EffectivenessReview = table.Column<string>(type: "TEXT", nullable: true),
                    EvidenceDocumentId = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContingencyIncidents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContingencyIncidents_Documents_EvidenceDocumentId",
                        column: x => x.EvidenceDocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ContingencyAffectedStudies",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    ContingencyIncidentId = table.Column<string>(type: "TEXT", nullable: false),
                    ReferenceCode = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    StudyOrProcess = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Priority = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    StabilityDeadline = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Decision = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    LimitationOrCommunication = table.Column<string>(type: "TEXT", nullable: true),
                    RecordedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContingencyAffectedStudies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContingencyAffectedStudies_ContingencyIncidents_ContingencyIncidentId",
                        column: x => x.ContingencyIncidentId,
                        principalTable: "ContingencyIncidents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ContingencyManualProcessings",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    ContingencyIncidentId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RequestReference = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Activity = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    PerformedBy = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ReconciledWithLis = table.Column<bool>(type: "INTEGER", nullable: false),
                    ReconciledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReconciledByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ReconciliationNotes = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContingencyManualProcessings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContingencyManualProcessings_ContingencyIncidents_ContingencyIncidentId",
                        column: x => x.ContingencyIncidentId,
                        principalTable: "ContingencyIncidents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContingencyAffectedStudies_ContingencyIncidentId",
                table: "ContingencyAffectedStudies",
                column: "ContingencyIncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_ContingencyIncidents_EvidenceDocumentId",
                table: "ContingencyIncidents",
                column: "EvidenceDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_ContingencyIncidents_IncidentNumber",
                table: "ContingencyIncidents",
                column: "IncidentNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContingencyManualProcessings_ContingencyIncidentId",
                table: "ContingencyManualProcessings",
                column: "ContingencyIncidentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContingencyAffectedStudies");

            migrationBuilder.DropTable(
                name: "ContingencyManualProcessings");

            migrationBuilder.DropTable(
                name: "ContingencyIncidents");
        }
    }
}
