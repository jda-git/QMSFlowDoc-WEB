using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProcessMapControl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProcessMaps",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    MapNumber = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    TemplateVersion = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Scope = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    MatrixJson = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousMapId = table.Column<string>(type: "TEXT", nullable: true),
                    GraphDocumentVersionId = table.Column<string>(type: "TEXT", nullable: true),
                    GraphEvidenceSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    EffectiveFrom = table.Column<DateTime>(type: "TEXT", nullable: false),
                    InitialReviewDueDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ChangeReason = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ApprovedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ApprovalNotes = table.Column<string>(type: "TEXT", nullable: true),
                    EndedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EndedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    EndReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessMaps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProcessMaps_DocumentVersions_GraphDocumentVersionId",
                        column: x => x.GraphDocumentVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcessMaps_ProcessMaps_PreviousMapId",
                        column: x => x.PreviousMapId,
                        principalTable: "ProcessMaps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProcessMapReviews",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    ProcessMapRecordId = table.Column<string>(type: "TEXT", nullable: false),
                    ReviewNumber = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    ReviewDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Participants = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Decision = table.Column<int>(type: "INTEGER", nullable: false),
                    Conclusions = table.Column<string>(type: "TEXT", maxLength: 8000, nullable: false),
                    ActionPlan = table.Column<string>(type: "TEXT", nullable: true),
                    ActionOwnerStaffId = table.Column<string>(type: "TEXT", nullable: true),
                    ActionOwnerName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ActionDueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NextReviewDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReviewedVersionSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    EvidenceDocumentVersionId = table.Column<string>(type: "TEXT", nullable: true),
                    EvidenceSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    ConfirmedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ConfirmedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ConfirmedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    ActionsCompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EffectivenessReview = table.Column<string>(type: "TEXT", nullable: true),
                    ActionsCompletedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    IsAnnulled = table.Column<bool>(type: "INTEGER", nullable: false),
                    AnnulmentReason = table.Column<string>(type: "TEXT", nullable: true),
                    AnnulledByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    AnnulledAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessMapReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProcessMapReviews_DocumentVersions_EvidenceDocumentVersionId",
                        column: x => x.EvidenceDocumentVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcessMapReviews_ProcessMaps_ProcessMapRecordId",
                        column: x => x.ProcessMapRecordId,
                        principalTable: "ProcessMaps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcessMapReviews_StaffProfiles_ActionOwnerStaffId",
                        column: x => x.ActionOwnerStaffId,
                        principalTable: "StaffProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProcessMapReviews_ActionOwnerStaffId",
                table: "ProcessMapReviews",
                column: "ActionOwnerStaffId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessMapReviews_EvidenceDocumentVersionId",
                table: "ProcessMapReviews",
                column: "EvidenceDocumentVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessMapReviews_ProcessMapRecordId",
                table: "ProcessMapReviews",
                column: "ProcessMapRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessMapReviews_ReviewNumber",
                table: "ProcessMapReviews",
                column: "ReviewNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcessMaps_GraphDocumentVersionId",
                table: "ProcessMaps",
                column: "GraphDocumentVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessMaps_MapNumber_Version",
                table: "ProcessMaps",
                columns: new[] { "MapNumber", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcessMaps_PreviousMapId",
                table: "ProcessMaps",
                column: "PreviousMapId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProcessMapReviews");

            migrationBuilder.DropTable(
                name: "ProcessMaps");
        }
    }
}
